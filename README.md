# Polyculture Tracker

A [SMAPI](https://smapi.io) mod for Stardew Valley that highlights the **28 specific crops** that count toward the **Polyculture** achievement in the Collections → Shipped tab.

The achievement requires shipping at least **15 of each of those 28 crops** — not every item in the tab. This mod shows you, at a glance, which of those crops you've reached the threshold for and which ones are still in progress.

---

## What it does

Each of the 28 Polyculture crops gets a small visual indicator based on how many you've shipped. Other items in the tab (fish, artisan goods, forage, etc.) are not affected.

| State | Meaning |
|---|---|
| **Complete indicator** (gold by default) | You've shipped 15 or more — counts toward Polyculture |
| **Incomplete indicator** (blue by default) | You've shipped at least one, but not 15 yet |
| No indicator | You haven't shipped any yet |

There are three indicator styles to choose from:

- **Outline** *(default)* — a pixel-perfect coloured silhouette border traced around the crop sprite
- **Star** — a small gold star in the top-right corner of the item cell, sitting on a coloured circle
- **Circle** — a glowing filled circle behind the item sprite

---

## Requirements

- [SMAPI](https://smapi.io) 4.0 or later
- Stardew Valley 1.6 or later

### Optional

- [Generic Mod Config Menu](https://www.nexusmods.com/stardewvalley/mods/5098) — provides an in-game settings screen. Without it the mod still works; edit `config.json` in the mod folder instead.

---

## Installation

1. Install SMAPI if you haven't already.
2. Unzip the mod folder into `Stardew Valley/Mods/`.
3. Launch the game through SMAPI.

---

## Configuration

Settings are saved to `Mods/PolycultureTracker/config.json`. With Generic Mod Config Menu installed you can change them in-game from the title screen under **Mod Options**.

| Setting | Default | Description |
|---|---|---|
| `Enabled` | `true` | Master toggle. Disables all indicators when false. |
| `IndicatorStyle` | `"Outline"` | Visual style: `"Star"`, `"Outline"`, or `"Circle"`. |
| `OutlineR/G/B` | `255, 200, 0` | Colour for complete indicators (gold). |
| `IncompleteR/G/B` | `80, 160, 240` | Colour for incomplete indicators (blue). |

---

## Compatibility

- **Multiplayer:** works correctly in both split-screen co-op and online. Each player's shipped count (`Game1.player.basicShipped`) is tracked individually, so indicators reflect the current player's progress on their own screen.
- **Save files:** no save data is written. The mod reads existing shipped counts and adds a purely visual overlay.
- **Android:** untested.

---

## Source code

[github.com/alvesgu/stardew-polyculture-tracker](https://github.com/alvesgu/stardew-polyculture-tracker) — MIT licence
