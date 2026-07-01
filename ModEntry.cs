// ModEntry.cs
// Highlights shipped crops in the Collections menu once the player has sent 15+.
// The Polyculture achievement requires shipping 15 of each crop.
//
// HOW IT WORKS
// ────────────
// Every frame that a menu is open, RenderedActiveMenu fires after the game has
// drawn the menu. We check whether it's the GameMenu on the Collections tab,
// and whether the Collections page is showing the Shipped sub-tab (index 0).
// For each item slot visible there, we look up the shipped count in
// Game1.player.basicShipped and draw a colored border if count >= Threshold.

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace PolycultureTracker;

public class ModEntry : Mod
{
    private ModConfig _config = null!;

    public override void Entry(IModHelper helper)
    {
        _config = helper.ReadConfig<ModConfig>();
        helper.Events.Display.RenderedActiveMenu += OnRenderedActiveMenu;
    }

    private void OnRenderedActiveMenu(object? sender, RenderedActiveMenuEventArgs e)
    {
        if (!_config.Enabled) return;
        if (!Context.IsWorldReady) return;

        // Only act inside the GameMenu on the Collections tab.
        if (Game1.activeClickableMenu is not GameMenu gameMenu) return;
        if (gameMenu.currentTab != GameMenu.collectionsTab) return;
        if (gameMenu.pages[gameMenu.currentTab] is not CollectionsPage page) return;

        // Sub-tab 0 is Shipped items.
        if (page.currentTab != 0) return;

        var shipped   = Game1.player.basicShipped;
        var highlight = new Color(_config.HighlightR, _config.HighlightG, _config.HighlightB);
        int bs        = Math.Max(1, _config.BorderThickness);

        // collections[tabIndex][pageIndex] = visible items on that page.
        if (!page.collections.TryGetValue(page.currentTab, out var pages)) return;
        if (page.currentPage >= pages.Count) return;

        foreach (var component in pages[page.currentPage])
        {
            if (!shipped.TryGetValue(component.name, out int count)) continue;
            if (count < _config.Threshold) continue;

            DrawBorder(e.SpriteBatch, component.bounds, bs, highlight);
        }
    }

    private static void DrawBorder(SpriteBatch b, Rectangle r, int t, Color c)
    {
        b.Draw(Game1.staminaRect, new Rectangle(r.X,           r.Y,            r.Width, t),        c); // top
        b.Draw(Game1.staminaRect, new Rectangle(r.X,           r.Bottom - t,   r.Width, t),        c); // bottom
        b.Draw(Game1.staminaRect, new Rectangle(r.X,           r.Y,            t,       r.Height), c); // left
        b.Draw(Game1.staminaRect, new Rectangle(r.Right - t,   r.Y,            t,       r.Height), c); // right
    }
}
