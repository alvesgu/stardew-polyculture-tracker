// ModEntry.cs
// Highlights the 28 specific crops that count toward the Polyculture achievement
// in the Collections → Shipped tab. The achievement requires shipping at least 15
// of each of those crops — not every item in the tab.
//
// ── DRAW ORDER PROBLEM ──────────────────────────────────────────────────────────
// MonoGame's SpriteBatch has no z-index; draw call order determines what appears
// on top. SMAPI exposes two hooks around the active menu's draw() call:
//
//   RenderingActiveMenu  → fires BEFORE IClickableMenu.draw()
//   RenderedActiveMenu   → fires AFTER  IClickableMenu.draw()
//
// Anything drawn in RenderedActiveMenu lands on top of everything the menu drew,
// including its item-detail popup. If we drew indicators there naively they would
// cover the popup.
//
// ── OUR SOLUTION ────────────────────────────────────────────────────────────────
// In RenderingActiveMenu we set component.visible = false on every discovered item
// that is NOT currently under the popup. The game's CollectionsPage.draw() skips
// invisible components, so those items are not drawn. The game draws the background,
// the one hovered item, and the popup on top of it — all at the correct Z layer.
//
// In RenderedActiveMenu we restore visibility, then redraw those items ourselves
// together with their indicator overlays. Because we control this second draw pass,
// indicators end up above those items but the popup (drawn earlier by the game)
// remains untouched. Final draw order per frame:
//
//   background → hovered item → popup → (our) other items + indicators
//
// ── POPUP DETECTION ─────────────────────────────────────────────────────────────
// CollectionsPage.hoverText is a private string that is non-empty whenever the game
// is showing an item detail popup. We read it via cached reflection. When it is
// non-empty we estimate the popup's screen rectangle (roughly 350×280 px at
// cursor + 32, 32, clamped to viewport) and leave any item whose bounds intersect
// that rectangle for the game to draw — so those items stay below the popup.

using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData.Objects;
using StardewValley.Menus;

namespace PolycultureTracker;

public class ModEntry : Mod
{
    private ModConfig _config = null!;

    // Live RGB values updated by OnFieldChanged as the player moves GMCM sliders.
    // We can't read _config for the preview because GMCM only writes to _config on
    // Save, so the sliders and the colour swatch would be out of sync mid-session.
    private int _previewR, _previewG, _previewB;
    private int _previewIncompleteR, _previewIncompleteG, _previewIncompleteB;

    // Filled in RenderingActiveMenu; drained in RenderedActiveMenu. Stored as a
    // field (not a local) so both event handlers can access the same list within
    // the same frame without allocating a new collection every frame.
    private readonly List<ClickableTextureComponent> _hiddenComponents = new();

    // CollectionsPage.hoverText is private. We reflect on it once at startup and
    // cache the FieldInfo so per-frame access costs only a virtual call, not a
    // repeated string-based lookup.
    private static readonly FieldInfo? _hoverTextField =
        typeof(CollectionsPage).GetField("hoverText", BindingFlags.NonPublic | BindingFlags.Instance);

    // The exactly 28 crop names that count toward the Polyculture achievement.
    // We match these against Data/Objects at startup to get their item IDs, so the
    // set works correctly regardless of the internal numeric IDs assigned by the game.
    private static readonly HashSet<string> PolycultureCropNames = new(StringComparer.OrdinalIgnoreCase)
    {
        // Spring
        "Cauliflower", "Coffee Bean", "Garlic", "Green Bean", "Kale",
        "Parsnip", "Potato", "Rhubarb", "Strawberry",
        // Summer
        "Blueberry", "Corn", "Hops", "Hot Pepper", "Melon",
        "Radish", "Red Cabbage", "Starfruit", "Tomato", "Wheat",
        // Fall
        "Amaranth", "Artichoke", "Beet", "Bok Choy", "Cranberries",
        "Eggplant", "Grape", "Pumpkin", "Yam",
    };

    // Item IDs (unqualified string IDs matching keys in basicShipped) for the 28
    // Polyculture crops. Populated once in OnGameLaunched from the game's object data.
    private readonly HashSet<string> _polycultureIds = new();

    // Maps (texture, sourceRect) → list of sprite-local pixel positions that lie
    // just outside the sprite's opaque silhouette. Built once per unique sprite on
    // first use; collection items all share the same tilesheet so this stays small.
    private static readonly Dictionary<(Texture2D, Rectangle), List<Point>> _outerCache = new();

    public override void Entry(IModHelper helper)
    {
        _config = helper.ReadConfig<ModConfig>();
        helper.Events.Display.RenderingActiveMenu += OnRenderingActiveMenu;
        helper.Events.Display.RenderedActiveMenu  += OnRenderedActiveMenu;
        helper.Events.GameLoop.GameLaunched       += OnGameLaunched;
    }

    // ── GMCM REGISTRATION ───────────────────────────────────────────────────────

    private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
    {
        var gmcm = Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
        if (gmcm is null) return; // GMCM not installed — players edit config.json by hand

        gmcm.Register(
            mod:   ModManifest,
            reset: () =>
            {
                // Reinstate defaults and sync both colour previews so swatches
                // immediately reflect the reset rather than showing stale colours.
                _config = new ModConfig();
                _previewR = _config.OutlineR;
                _previewG = _config.OutlineG;
                _previewB = _config.OutlineB;
                _previewIncompleteR = _config.IncompleteR;
                _previewIncompleteG = _config.IncompleteG;
                _previewIncompleteB = _config.IncompleteB;
            },
            save: () => Helper.WriteConfig(_config));

        gmcm.AddBoolOption(
            mod:      ModManifest,
            getValue: () => _config.Enabled,
            setValue: v => _config.Enabled = v,
            name:     () => "Enabled");

        // AddTextOption renders as a cycle button (← value →) in GMCM.
        // We use it instead of multiple checkboxes because GMCM checkboxes don't
        // deselect each other in real time when writing to a shared backing field.
        gmcm.AddTextOption(
            mod:           ModManifest,
            getValue:      () => _config.IndicatorStyle,
            setValue:      v  => _config.IndicatorStyle = v,
            name:          () => "Indicator style",
            allowedValues: new[] { "Star", "Outline", "Circle" });

        // ── Complete colour (R/G/B sliders + live swatch) ──────────────────────
        gmcm.AddSectionTitle(mod: ModManifest, text: () => "Complete");

        gmcm.AddNumberOption(mod: ModManifest,
            getValue: () => _config.OutlineR, setValue: v => _config.OutlineR = v,
            name: () => "Red",   min: 0, max: 255, fieldId: "OutlineR");
        gmcm.AddNumberOption(mod: ModManifest,
            getValue: () => _config.OutlineG, setValue: v => _config.OutlineG = v,
            name: () => "Green", min: 0, max: 255, fieldId: "OutlineG");
        gmcm.AddNumberOption(mod: ModManifest,
            getValue: () => _config.OutlineB, setValue: v => _config.OutlineB = v,
            name: () => "Blue",  min: 0, max: 255, fieldId: "OutlineB");

        // OnFieldChanged fires while sliders move (before Save). We update the
        // _preview fields so AddComplexOption's draw callback shows the live colour.
        gmcm.OnFieldChanged(ModManifest, (fieldId, value) =>
        {
            if      (fieldId == "OutlineR")    _previewR           = (int)value;
            else if (fieldId == "OutlineG")    _previewG           = (int)value;
            else if (fieldId == "OutlineB")    _previewB           = (int)value;
            else if (fieldId == "IncompleteR") _previewIncompleteR = (int)value;
            else if (fieldId == "IncompleteG") _previewIncompleteG = (int)value;
            else if (fieldId == "IncompleteB") _previewIncompleteB = (int)value;
        });

        gmcm.AddComplexOption(
            mod:              ModManifest,
            name:             () => "Color preview",
            height:           () => 36,
            // Sync preview to saved config when the menu opens (not just on slider move)
            // so the swatch shows the correct saved colour from the start.
            beforeMenuOpened: () =>
            {
                _previewR = _config.OutlineR;
                _previewG = _config.OutlineG;
                _previewB = _config.OutlineB;
            },
            draw: (b, pos) =>
            {
                b.Draw(Game1.staminaRect,
                    new Rectangle((int)pos.X, (int)pos.Y, 200, 28),
                    new Color(_previewR, _previewG, _previewB));
            });

        // ── Incomplete colour (R/G/B sliders + live swatch) ────────────────────
        gmcm.AddSectionTitle(mod: ModManifest, text: () => "Incomplete");

        gmcm.AddNumberOption(mod: ModManifest,
            getValue: () => _config.IncompleteR, setValue: v => _config.IncompleteR = v,
            name: () => "Red",   min: 0, max: 255, fieldId: "IncompleteR");
        gmcm.AddNumberOption(mod: ModManifest,
            getValue: () => _config.IncompleteG, setValue: v => _config.IncompleteG = v,
            name: () => "Green", min: 0, max: 255, fieldId: "IncompleteG");
        gmcm.AddNumberOption(mod: ModManifest,
            getValue: () => _config.IncompleteB, setValue: v => _config.IncompleteB = v,
            name: () => "Blue",  min: 0, max: 255, fieldId: "IncompleteB");

        gmcm.AddComplexOption(
            mod:              ModManifest,
            name:             () => "Color preview",
            height:           () => 36,
            beforeMenuOpened: () =>
            {
                _previewIncompleteR = _config.IncompleteR;
                _previewIncompleteG = _config.IncompleteG;
                _previewIncompleteB = _config.IncompleteB;
            },
            draw: (b, pos) =>
            {
                b.Draw(Game1.staminaRect,
                    new Rectangle((int)pos.X, (int)pos.Y, 200, 28),
                    new Color(_previewIncompleteR, _previewIncompleteG, _previewIncompleteB));
            });

        // Build the item-ID set for the 28 Polyculture crops by matching their
        // display names against Data/Objects. Using names instead of hardcoded IDs
        // is safer because SV's internal IDs can differ between platforms/versions.
        var objectData = Helper.GameContent.Load<Dictionary<string, ObjectData>>("Data/Objects");
        foreach (var (id, data) in objectData)
            if (PolycultureCropNames.Contains(data.Name))
                _polycultureIds.Add(id);

        Monitor.Log($"Tracking {_polycultureIds.Count}/28 Polyculture crop IDs.", LogLevel.Debug);
    }

    // ── MENU GUARD ──────────────────────────────────────────────────────────────

    // Returns the CollectionsPage if the player is currently on the Shipped sub-tab,
    // or null if any precondition fails. Centralises the menu hierarchy check that
    // both event handlers need.
    //
    // Menu hierarchy: GameMenu → pages[collectionsTab] (CollectionsPage)
    //                 CollectionsPage → currentTab 0 = Shipped
    private CollectionsPage? GetShippedPage()
    {
        if (!_config.Enabled) return null;
        if (!Context.IsWorldReady) return null;
        if (Game1.activeClickableMenu is not GameMenu gameMenu) return null;
        if (gameMenu.currentTab != GameMenu.collectionsTab) return null;
        if (gameMenu.pages[gameMenu.currentTab] is not CollectionsPage page) return null;
        if (page.currentTab != 0) return null; // sub-tab 0 = Shipped
        return page;
    }

    // ── FRAME PIPELINE ──────────────────────────────────────────────────────────

    // Runs BEFORE CollectionsPage.draw(). Hides every discovered item that is not
    // under the popup so the game skips drawing it. Items left visible here will be
    // drawn by the game at the correct Z layer (below the popup).
    private void OnRenderingActiveMenu(object? sender, RenderingActiveMenuEventArgs e)
    {
        _hiddenComponents.Clear();
        var page = GetShippedPage();
        if (page is null) return;
        if (!page.collections.TryGetValue(page.currentTab, out var pages)) return;
        if (page.currentPage >= pages.Count) return;

        var shipped  = Game1.player.basicShipped; // Dictionary<string, int> — unqualified item ID → total shipped
        var mousePos = new Point(Game1.getMouseX(), Game1.getMouseY());

        // Estimate the popup rectangle when hoverText is non-empty.
        // CollectionsPage.hoverText is set to the item's description whenever the
        // cursor (or gamepad selector) is over a discovered item. The popup itself
        // is roughly 350×280 px, drawn at cursor + (32, 32), clamped to the viewport.
        var hoverText = _hoverTextField?.GetValue(page) as string;
        Rectangle? popupRect = null;
        if (!string.IsNullOrEmpty(hoverText))
        {
            const int pw = 350, ph = 280;
            int px = Math.Max(0, Math.Min(mousePos.X + 32, Game1.uiViewport.Width  - pw));
            int py = Math.Max(0, Math.Min(mousePos.Y + 32, Game1.uiViewport.Height - ph));
            popupRect = new Rectangle(px, py, pw, ph);
        }

        // component.name format: "{itemId} {bool} {bool}" — only the first token is
        // the item ID. The item ID matches keys in Game1.player.basicShipped.
        foreach (var component in pages[page.currentPage])
        {
            var itemId = component.name.Split(' ')[0];
            if (!_polycultureIds.Contains(itemId)) continue; // not one of the 28 — no indicator
            shipped.TryGetValue(itemId, out int count);
            if (count <= 0) continue; // not yet shipped — game draws the shadow sprite; we skip it

            // Items under the estimated popup stay visible so the game draws them
            // under the popup at the correct layer.
            if (popupRect.HasValue && component.bounds.Intersects(popupRect.Value)) continue;
            // Without a popup, leave the single directly-hovered item visible too.
            if (!popupRect.HasValue && component.bounds.Contains(mousePos)) continue;

            component.visible = false;
            _hiddenComponents.Add(component);
        }
    }

    // Runs AFTER CollectionsPage.draw(). Restores visibility and redraws the hidden
    // items with their indicator overlays on top.
    private void OnRenderedActiveMenu(object? sender, RenderedActiveMenuEventArgs e)
    {
        // Restore visibility unconditionally so a mid-frame exception can't leave
        // items permanently invisible.
        foreach (var c in _hiddenComponents) c.visible = true;
        if (_hiddenComponents.Count == 0) return;

        var shipped = Game1.player.basicShipped;
        var b       = e.SpriteBatch;

        foreach (var component in _hiddenComponents)
        {
            var itemId = component.name.Split(' ')[0];
            shipped.TryGetValue(itemId, out int count);

            var completeColor   = new Color(_config.OutlineR,    _config.OutlineG,    _config.OutlineB);
            var incompleteColor = new Color(_config.IncompleteR, _config.IncompleteG, _config.IncompleteB);
            bool complete = count >= 15;

            switch (_config.IndicatorStyle)
            {
                case "Circle":
                    // DrawCircle draws the coloured circle first, then redraws the
                    // item sprite on top, so the circle reads as a glowing background.
                    DrawCircle(b, component, complete ? completeColor : incompleteColor);
                    break;

                case "Outline":
                    // Draw sprite first; outline pixels sit just outside the silhouette
                    // so they appear on top without covering the sprite itself.
                    b.Draw(component.texture, component.bounds, component.sourceRect, Color.White);
                    DrawOutline(b, component, complete ? completeColor : incompleteColor);
                    break;

                default: // "Star"
                    // Draw sprite first, then the star indicator in the top-right corner.
                    // Incomplete stars are drawn at 50% opacity so they read as "in progress".
                    b.Draw(component.texture, component.bounds, component.sourceRect, Color.White);
                    DrawStar(b, component.bounds,
                        complete ? completeColor : incompleteColor,
                        complete ? 1.0f : 0.5f);
                    break;
            }
        }

        _hiddenComponents.Clear();
    }

    // ── INDICATOR DRAWING ───────────────────────────────────────────────────────

    // Draws a coloured circle behind a gold star sprite in the top-right corner of
    // the item cell. The star sprite lives in Game1.mouseCursors at (192, 128, 64, 64)
    // and is the large gold star used for quality ratings. We scale it to 16×16 px.
    // opacity: 1.0 for complete, 0.5 for incomplete (dims the star, not the circle).
    private static void DrawStar(SpriteBatch b, Rectangle itemBounds, Color circleColor, float opacity = 1.0f)
    {
        const int starSize = 16;
        var starSrc = new Rectangle(192, 128, 64, 64); // gold star in Game1.mouseCursors
        int x  = itemBounds.Right - starSize;
        int y  = itemBounds.Y;
        int cx = x + starSize / 2;
        int cy = y + starSize / 2;

        FillCircle(b, cx, cy, starSize / 2 + 2, circleColor); // coloured backdrop
        b.Draw(Game1.mouseCursors, new Rectangle(x, y, starSize, starSize), starSrc, Color.White * opacity);
    }

    // Draws a glowing filled circle behind the item sprite.
    // Two concentric fills create a soft glow: a faint outer ring and a brighter core.
    // The item sprite is then redrawn on top so it appears to float over the circle.
    private static void DrawCircle(SpriteBatch b, ClickableTextureComponent component, Color color)
    {
        int cx = component.bounds.Center.X;
        int cy = component.bounds.Center.Y;
        int r  = Math.Min(component.bounds.Width, component.bounds.Height) / 2 - 2;

        FillCircle(b, cx, cy, r + 5, color * 0.25f); // faint outer glow
        FillCircle(b, cx, cy, r,     color * 0.65f); // brighter filled core

        b.Draw(component.texture, component.bounds, component.sourceRect, Color.White);
    }

    // Scanline circle fill. For each horizontal row within the circle, computes the
    // half-width via the Pythagorean theorem and draws a 1-pixel-tall rectangle.
    // Game1.staminaRect is a 1×1 solid white pixel texture used as a colour source.
    private static void FillCircle(SpriteBatch b, int cx, int cy, int r, Color color)
    {
        for (int dy = -r; dy <= r; dy++)
        {
            int dx = (int)Math.Sqrt((double)(r * r - dy * dy));
            b.Draw(Game1.staminaRect, new Rectangle(cx - dx, cy + dy, dx * 2, 1), color);
        }
    }

    // Builds (and caches) the set of sprite-local pixel positions that are
    // transparent themselves but adjacent (8-directional) to an opaque pixel.
    // Drawing solid-colour 1×1 tiles at these positions — scaled to match the
    // item's on-screen pixel size — produces a pixel-perfect silhouette outline.
    //
    // GetData() reads the full texture from the GPU to a CPU array; this is slow,
    // so results are cached by (texture, sourceRect). Collection items all share
    // the same tilesheet (the spring/summer/fall crop sheet) so the cache stays
    // small and each sprite is only processed once per session.
    private static List<Point> GetOuterPixels(Texture2D texture, Rectangle src)
    {
        if (_outerCache.TryGetValue((texture, src), out var cached)) return cached;

        var all = new Color[texture.Width * texture.Height];
        texture.GetData(all);

        bool HasOpaque(int x, int y) =>
            x >= src.Left && x < src.Right && y >= src.Top && y < src.Bottom
            && all[y * texture.Width + x].A >= 32; // threshold avoids aliasing fringe pixels

        var outer = new HashSet<Point>();
        for (int y = src.Top; y < src.Bottom; y++)
            for (int x = src.Left; x < src.Right; x++)
            {
                if (!HasOpaque(x, y)) continue;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        if (!HasOpaque(x + dx, y + dy))
                            // Store position relative to the top-left of the source rect
                            // so it can be scaled to any destination size later.
                            outer.Add(new Point(x + dx - src.Left, y + dy - src.Top));
                    }
            }

        return _outerCache[(texture, src)] = outer.ToList();
    }

    // Draws the sprite's silhouette outline using the outer-pixel set.
    // pw/ph (pixel width/height) is the scale factor: SV items are typically drawn
    // at 4× their source size (e.g. 16×16 source → 64×64 destination), so each
    // outline "pixel" maps to a 4×4 block on screen.
    private void DrawOutline(SpriteBatch b, ClickableTextureComponent component, Color color)
    {
        if (component.texture == null) return;
        var src  = component.sourceRect;
        var dest = component.bounds;
        int pw   = Math.Max(1, dest.Width  / src.Width);
        int ph   = Math.Max(1, dest.Height / src.Height);

        foreach (var pt in GetOuterPixels(component.texture, src))
            b.Draw(Game1.staminaRect,
                new Rectangle(dest.X + pt.X * pw, dest.Y + pt.Y * ph, pw, ph),
                color);
    }
}
