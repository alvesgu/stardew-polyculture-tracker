// IGenericModConfigMenuApi.cs
// Minimal interface stub for the Generic Mod Config Menu (GMCM) API.
//
// WHAT IS GMCM?
// ─────────────
// Generic Mod Config Menu (mod id: spacechase0.GenericModConfigMenu) is a popular
// SMAPI mod that provides a shared in-game settings screen reachable from the title
// screen via "Mod Options". Instead of editing config.json by hand, players can
// adjust every mod's settings through a friendly UI with sliders, checkboxes, etc.
//
// HOW THIS STUB WORKS
// ────────────────────
// SMAPI lets mods share an API object through Helper.ModRegistry.GetApi<T>().
// T must be an interface — SMAPI generates a runtime proxy that wraps the real
// GMCM implementation. We only declare the methods we actually call; unused GMCM
// methods don't need to appear here.
//
// If GMCM is not installed, GetApi<T>() returns null and we skip registration
// silently. The mod still works — players just edit config.json by hand.

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;

namespace PolycultureTracker;

public interface IGenericModConfigMenuApi
{
    // Registers this mod with GMCM so it appears in the options list.
    // reset is called when the player clicks "Reset to Default".
    // save  is called when the player clicks "Save".
    // Must be called before adding any options.
    void Register(IManifest mod, Action reset, Action save, bool titleScreenOnly = false);

    // Adds a non-interactive section heading — purely visual.
    void AddSectionTitle(IManifest mod, Func<string> text, Func<string>? tooltip = null);

    // Adds a checkbox for a boolean setting.
    void AddBoolOption(IManifest mod, Func<bool> getValue, Action<bool> setValue, Func<string> name,
        Func<string>? tooltip = null, string? fieldId = null);

    // Adds an integer slider (e.g. R/G/B channel 0–255).
    // fieldId is required when you need to identify this option in OnFieldChanged.
    void AddNumberOption(IManifest mod, Func<int> getValue, Action<int> setValue, Func<string> name,
        Func<string>? tooltip = null, int? min = null, int? max = null, int? interval = null,
        Func<int, string>? formatValue = null, string? fieldId = null);

    // Adds a cycle button that steps through a fixed list of string values.
    // We use this for IndicatorStyle instead of separate checkboxes because GMCM
    // doesn't natively support radio buttons — multiple checkboxes writing to the
    // same field don't visually deselect each other in real time.
    void AddTextOption(IManifest mod, Func<string> getValue, Action<string> setValue, Func<string> name,
        Func<string>? tooltip = null, string[]? allowedValues = null,
        Func<string, string>? formatAllowedValue = null, string? fieldId = null);

    // Adds a fully custom control drawn via SpriteBatch every frame.
    // We use this to render a live colour swatch next to the R/G/B sliders.
    // beforeMenuOpened syncs the preview fields from _config when the menu opens,
    // so the swatch shows the saved colour rather than leftover state from last session.
    void AddComplexOption(IManifest mod, Func<string> name, Action<SpriteBatch, Vector2> draw,
        Func<string>? tooltip = null, Action? beforeMenuOpened = null, Action? beforeSave = null,
        Action? afterSave = null, Action? beforeReset = null, Action? afterReset = null,
        Action? beforeMenuClosed = null, Func<int>? height = null, string? fieldId = null);

    // Registers a callback fired every time any option value changes while the menu
    // is open (before Save is clicked). The callback receives the fieldId string and
    // the new value as a boxed object. We use this to update _previewR/G/B so the
    // colour swatch reflects slider movement in real time without waiting for Save.
    void OnFieldChanged(IManifest mod, Action<string, object> onChange);
}
