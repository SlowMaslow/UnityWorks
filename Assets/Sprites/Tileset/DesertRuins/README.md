# Desert Ruins

Cartoon sandstone terrain, generated with built-in image_gen on 2026-10-02.
Exact generation prompts for terrain and all four background layers: [GenerationPrompts.txt](GenerationPrompts.txt).

## Terrain

Expand `DesertRuins.png` in Unity Project to access 12 named sprites.
The source is 1448 × 1086. Wall/platform cells are 342 × 342 at 342 PPU. Ground cells are cropped to 342 × 298 to remove their top padding without including an extra masonry course below. Use Sliced draw mode and Size (1, 1) for Ground sprites; the test level is configured accordingly. Colliders retain their original dimensions.
The source artwork is retained unmodified. Import rectangles exclude the outer sheet margin.

| Names | Use |
| --- | --- |
| GroundLeft, GroundMiddle, GroundCracked, GroundRight | Sand-capped top row of solid terrain |
| WallLeft, WallFill, WallCarved, WallRight | Wall rows below the ground |
| PlatformLeft, PlatformMiddle, PlatformMosaic, PlatformRight | Floating platforms with exposed underside |
| WallBottom (separate PNG) | Exposed bottom of a wall; three broad stones and a shallow broken underside |

`Tools → ClimbUp → Fix Desert Tile Seams` updates existing sprite rectangles through the Sprite Editor data provider, retaining sprite IDs, and maps the bottom caps in Level_13. The revised bottom sprite uses a square import crop to remove transparent padding; its prompt is in `WallBottomPrompt.txt`.

Middle pieces can be repeated; use left/right caps only at the exposed ends.
These are art sprites, not collision prefabs. Keep terrain collision aligned to the walkable surface when making levels; the irregular sand edge does not define a physics surface automatically.
No existing terrain assets or levels were replaced.

## Background

See `Assets/Sprites/Parallax/DesertRuins/README.md` for the four-layer prefab.
To restore import settings and rebuild that prefab: **Tools → ClimbUp → Prepare Desert Ruins Art** (outside Play Mode).
