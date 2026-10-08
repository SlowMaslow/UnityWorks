# Desert Ruins parallax

`DesertRuinsParallax.prefab` contains four independently moving layers using the existing `ParallaxLayer` component:

| Layer | Art | Factor X / Y | Sorting order |
| --- | --- | --- | --- |
| 01_Sky | Opaque sky and warm haze | 1 / 1 | -100 |
| 02_Dunes | Distant dunes and mesas, transparent above | .96 / .98 | -99 |
| 03_Ruins | Ancient sandstone architecture, transparent arches | .88 / .94 | -98 |
| 04_Rubble | Nearby rubble and broken columns | .76 / .88 | -97 |

All images are 1672 × 941, imported at 130.625 PPU for a shared width of 12.8 world units (approximately 7.2 high). Use uniform scale on the root to cover the camera and its full travel with some overscan. Place the root behind the 3D character in camera depth; sorting order orders sprites, not all opaque 3D geometry.

The prefab uses finite panoramas (`tileHorizontal = false`). The generated left and right boundaries are not certified seamless: do not enable infinite horizontal tiling without an edge-matching pass. For taller or wider levels, fit and test the background coverage with the actual camera route.

No gameplay scene was modified. A combined terrain/background preview was rendered in an isolated Unity preview scene at `Temp/ArtReview/DesertRuins.png`.

Created with built-in image_gen. Full prompts: `Assets/Sprites/Tileset/DesertRuins/GenerationPrompts.txt`.
