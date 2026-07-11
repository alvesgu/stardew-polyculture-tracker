// ModConfig.cs
// Holds all player-configurable settings for Polyculture Tracker.
//
// SMAPI automatically serialises this class to/from Mods/PolycultureTracker/config.json.
// On first launch the file is created with the defaults defined here. Fields added in
// later versions are backfilled with their defaults, so upgrading never breaks an
// existing config.  Players can edit the file by hand or use Generic Mod Config Menu.

namespace PolycultureTracker;

public class ModConfig
{
    // Master switch. When false the mod does nothing and imposes no per-frame cost.
    public bool Enabled { get; set; } = true;

    // Which visual style to use. Accepted values: "Star", "Outline", "Circle".
    // Changed via the GMCM cycle button; stored as a string so adding future styles
    // is backwards-compatible (unknown values fall through to the default "Star" branch).
    public string IndicatorStyle { get; set; } = "Outline";

    // RGB colour for items that have reached 15+ shipped (the Polyculture threshold).
    // Defaults to gold (255, 200, 0).  Used by all three indicator styles.
    public int OutlineR { get; set; } = 255;
    public int OutlineG { get; set; } = 200;
    public int OutlineB { get; set; } = 0;

    // RGB colour for items that have been shipped at least once but not yet 15 times.
    // Defaults to blue (80, 160, 240).  Used by all three indicator styles.
    public int IncompleteR { get; set; } = 80;
    public int IncompleteG { get; set; } = 160;
    public int IncompleteB { get; set; } = 240;
}
