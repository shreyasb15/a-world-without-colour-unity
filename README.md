# A World Without Colour: painting prototype

A first-person prototype of the core mechanic: the world starts grey, and you paint each object back to its true colour. Painted coverage is measured per object and per area. When 80% of the street is colourful, the street "comes alive" and the gate to the next area opens.

**Unity 6000.5.4f1 · URP 17.5 · Input System 1.19**

## Play it

1. Open this folder in Unity Hub (Unity 6000.5.4f1).
2. Open `Assets/_Project/Scenes/PaintingPrototype.unity` and press Play.

| Control | Action |
|---|---|
| WASD / mouse | Move / look |
| Left mouse (hold) | Paint |
| 1 / 2 / 3 or mouse wheel | Brush / Roller / Wide Roller |
| E (looking at a paint bucket) | Refill paint |
| Shift / Space | Sprint / jump |
| Esc | Pause (shows the controls; click to resume) |

Gamepad works too: right trigger paints, X/West refills.

## How painting works

- Every paintable object gets its own **paint mask**, a render texture laid out on the mesh's **UV2** channel.
- A brush stroke draws the mesh "unwrapped" into its mask (`Hidden/AWWC/Paint Stamp`). Each texel checks how close its world position is to the stroke, so paint follows the 3D shape and flows across neighbouring objects. Faces pointing away from the painter are skipped, so you can't paint through a fence.
- The surface shader (`AWWC/Paintable Lit`) shows a grey version of the material's **True Colour** where the mask is empty, and the real colour where it's painted.
- **Coverage** is measured on the GPU: the mask's small mip is read back asynchronously and compared with a reference mip of the mesh's UV layout, which gives an exact painted share of the surface. Painted m² = coverage × the object's surface area.
- The paint **tank** drains by newly coloured m², so repainting is free. Refill at the striped paint buckets.

## Coins and the Paints & Co. shop

- You earn **1 coin per m²** of new colour, plus a **bonus for each finished object** (bigger objects pay more). Tune both on the Player's `PaintEconomy`.
- You start with only the **brush**. Look at the **Paints & Co. truck** parked on the street and press **E** to open the shop. Esc or E closes it.
- Each item in the shop is an `UpgradeDefinition` asset in `Assets/_Project/Upgrades`. Edit names, prices (`Costs`) and per-level values (`Values`, where element 0 is the starting value) in the Inspector. To add an item, create one via *Assets > Create > AWWC > Upgrade* and add it to the Player's `PlayerUpgrades` catalogue.
- Items: Roller and Wide Roller (tool unlocks), Bigger Tank, Quick Shoes (move speed), Extension Pole (reach), Wider Strokes (stroke width) and Coin Bonus.
- For testing, the Player's `Wallet` has an *Add 500 Coins* context-menu item.

## Saving

- **What's saved:** every painted object's paint mask, coins, upgrade levels, paint in the tank, the player's position, view and tool, and which areas are complete.
- **When:** every 30 s if something changed, about 2 s after a purchase or a completed area, and when the game quits (including leaving Play mode). The save loads automatically when the scene starts. Loading doesn't pay coins again, replay celebrations or use paint.
- **Where:** `Application.persistentDataPath/Saves/PaintingPrototype_slot1/`. `save.json` is readable; `paint.bin` holds the gzip-compressed masks (unpainted objects are skipped). On a Mac that's `~/Library/Application Support/<company>/A World Without Colour/Saves/`.
- **Start over:** press Esc, then click *Start over* twice. This deletes the save and restarts the scene.
- **Save IDs:** each `PaintableSurface` has a hidden save id, assigned automatically when the scene is saved or Play mode starts (copy-pasted duplicates get new ones). Moving or renaming objects keeps their paint. **AWWC > Rebuild Painting Prototype** regenerates the scene with new ids, so old saves won't match after a rebuild.
- Tune intervals and the slot name on the `SaveSystem` object in the scene.

## Presentation

- **HUD** (`Prefabs/HUD`): an area card (m² painted with a count-up, progress towards the goal, "objects left" near the end), a crosshair ring tinted with the colour of whatever you're aiming at, a paint meter in your current paint colour (it pulses when low), a tool hotbar with icons, first-time hints, the "came alive" banner, and a pause card with the controls. Everything is ordinary uGUI using the Fredoka font, so edit the prefab directly.
- **Feel** (`PaintFeedback` on the Player): paint droplets fly off the tool, sparkles and a chime when an object is fully painted (chimes rise in pitch in quick runs), confetti when an area comes alive, plus a painting loop and refill, empty and tool-switch sounds.
- **Post-processing** (`Settings/PostProcessing`): neutral tone mapping, a little extra exposure and saturation, soft bloom and a vignette.
- **Generated art and audio:** the UI sprites, FX textures and sound effects are made by `Tools/generate_ui_assets.py` (needs Pillow). Re-run it to tweak them, or replace the PNG/WAV files with your own.
- **Font:** Fredoka (Regular and SemiBold) by The Fredoka Project Authors, under the SIL Open Font License (`UI/Fonts/Fredoka-OFL.txt`).

## What's where (`Assets/_Project`)

| Folder | Contents |
|---|---|
| `Scenes/` | `PaintingPrototype.unity` |
| `Prefabs/` | `Player`, `HUD`, `PaintBucket_Refill`, and `Props/` (street segment, houses, cars, fence, trees, lamps…) |
| `Materials/Paintable/` | One material per "true colour". Change `True Colour` to change what an object becomes. Tick *Preview Fully Painted* to see the colour in the editor. |
| `Materials/Props/` | Regular URP Lit materials for things that aren't paintable |
| `Tools/` | `Tool_Brush`, `Tool_Roller`, `Tool_WideRoller` (reach, footprint, edge raggedness, paint use) |
| `Settings/PaintSettings` | Mask texels per metre, min/max mask size, coverage measurement rate |
| `Input/PainterControls` | Input actions (rebind here) |
| `Shaders/` | `PaintableLit.shader`, `PaintStamp.shader`, `ParticleUnlit.shader` |
| `UI/` | Fonts and sprites (rounded panels, crosshair ring, tool icons) |
| `FX/` | Particle materials and textures (droplets, sparkles, confetti) |
| `Audio/` | Sound effects |
| `Scripts/Runtime/` | `PaintSystem`, `PaintableSurface`, `PaintArea`, `PainterController`, `PaintTank`, `RefillStation`, `FirstPersonController`, `ToolViewModel`, `PaintHUD` |
| `Scripts/Editor/` | Prototype builder, the UV2 tool, the `PaintableSurface` inspector |
| `Meshes/Primitives/` | Generated prop meshes (size baked in, paint UVs added) |
| `Tests/` | PlayMode tests that paint through the real controller |

## Making your own objects paintable

1. Select the objects and run **AWWC > Painting > Generate Paint UVs for Selected**. This adds a UV2 layout, a `PaintableSurface` and a collider. For imported models you can instead tick *Generate Lightmap UVs* in the model's import settings, then add `PaintableSurface`.
2. Give them a material using the **AWWC/Paintable Lit** shader.
3. Put them under a `PaintArea` so they count towards its goal.

Tips:
- Scaling a paintable object stretches its mask texels. For big objects, prefer a mesh made at the right size.
- Faces that can never be seen (bottoms, faces pressed against other objects) still count as surface. Leave them out of the mesh, or untick `countsTowardsArea` on purely decorative parts.
- In Play mode the `PaintableSurface` inspector shows coverage and the live mask, with *Paint Fully* / *Clear Paint* buttons. `PaintArea` has a *Complete Now* context-menu item.

## Rebuilding the generated content

**AWWC > Rebuild Painting Prototype** regenerates the prefabs and the scene from `PrototypeBuilder.cs`. Materials, tool assets and Paint Settings are kept if they already exist. **Rebuilding overwrites hand edits to the prefabs and scene**, so once you start editing those by hand, treat them as the source of truth and stop rebuilding.

## Tests

Window > General > Test Runner > PlayMode > Run All. From the command line:

```bash
Unity -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults results.xml
```

Set the `AWWC_SHOT_DIR` environment variable to also save screenshots of the painted results.
