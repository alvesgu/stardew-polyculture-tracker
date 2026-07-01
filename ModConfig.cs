// ModConfig.cs
// Settings for Polyculture Tracker.
// SMAPI reads this from config.json on launch and writes it back when saved.
// Missing fields use the defaults defined here — safe to add new settings without breaking old configs.

namespace PolycultureTracker;

public class ModConfig
{
    /// <summary>Whether the highlight is shown at all.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>How many units must be shipped for a crop to be highlighted.</summary>
    public int Threshold { get; set; } = 15;

    // Highlight border color (0–255 per channel). Default: green.
    public int HighlightR { get; set; } = 50;
    public int HighlightG { get; set; } = 220;
    public int HighlightB { get; set; } = 50;

    /// <summary>Thickness of the highlight border in pixels.</summary>
    public int BorderThickness { get; set; } = 3;
}
