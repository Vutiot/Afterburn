# The two arenas in Unity

Copy these files into `Assets/Afterburn/Arenas/`, and `ArenaPrefabs.cs` into `Assets/Afterburn/Arenas/Editor/`.
Then run **Afterburn > Arenas > Build prefabs**. It makes `Arena Mine.prefab` and `Arena Wrecks.prefab`.
The same menu sets a scene's fog and sky.

Nothing here has been opened in Unity yet. The models were only checked by importing them again in Blender.

| File | Content |
| --- | --- |
| `arena-mine.fbx`, `arena-wrecks.fbx` | Metres, Y up, scale 1, north is -Z |
| `arena-*-light.png` | Colour and light together, 4096 x 4096. Shown unlit, without mipmaps |
| `arena-wrecks-sky.png` | Evening sky, for the Skybox/Panoramic shader |

## Parts of a model

| Name | Use |
| --- | --- |
| `Static_*`, `Storm`, `Cloud` | What you see, with the light texture. Clouds have no collider: ships hide in them |
| `Neon*`, `Lava` | Plain bright colours. They need Bloom in the scene's Volume |
| `Collider_Walls` | Walls, rocks, wrecks |
| `Collider_Floor` | The deadly floor: lava or storm |
| `Collider_Limit` | Wrecks only: the invisible edge of the arena, 660 m from the centre. It closes like a dome from 120 m up, and its top is at 300 m. Hitting it costs no Hull |
| `PointA_1` to `PointA_6` | Hidden cargo spots. The wrecks also have `PointA_7` and `PointA_8`, on the upper and lower floors of the giant wreck in the middle |
| `PointB_1`, `PointB_2` | Delivery points |
| `TeamStart_1`, `TeamStart_2` | Orange and blue starts, equally far from every point above (gap of 2.5% at most) |

The simulation finds places through marker components (AD-12), so turn the named empties into those components in `ArenaPrefabs.cs`.

## Which delivery point goes with which cargo spot

One of the two delivery points is always close to the cargo. Use the far one:

| Cargo spot | Mine | Wrecks |
| --- | --- | --- |
| `PointA_1` | `PointB_2`, 1427 m | `PointB_1`, 802 m |
| `PointA_2` | `PointB_1`, 1474 m | `PointB_2`, 969 m |
| `PointA_3` | `PointB_1`, 1384 m | `PointB_1`, 610 m |
| `PointA_4` | `PointB_1`, 822 m | `PointB_2`, 525 m |
| `PointA_5` | `PointB_1`, 843 m | `PointB_2`, 479 m |
| `PointA_6` | `PointB_2`, 1098 m | `PointB_1`, 970 m |
| `PointA_7` | | `PointB_2`, 514 m |
| `PointA_8` | | `PointB_2`, 593 m |

## Flying through the wrecks

- Around the middle runs an open loop of about 3.2 km, 420 to 535 m from the centre. The closest wall is 24 m away and the sharpest turn has a radius of about 120 m: room to keep a dash going.
- The middle is dense: a giant wreck with ten rooms on two floors (teal doors upstairs, violet doors downstairs), two hollow rings, stacks of containers, open frames and two wide galleries.
- The seven numbered ducts are for small, slow moves: 17 m wide.

## Make them again

Needs Python 3.13 with `bpy`, `numpy`, `scipy` and `pillow`. From `source/`, for `mine` or `wrecks`:

```
python check.py mine            # size, leaks, equal distances, hidden cargo
python tour.py mine out         # guided flight of the web visit
python bake.py mine out 4096 20 # light, about 15 minutes on 4 cores
python export.py mine out       # Unity and web files
```
