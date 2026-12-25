# The two arenas in Unity

After a new export, replace the models and light textures here. Then, in Unity's **Afterburn > Arenas** menu:

- **Build prefabs** makes `Arena Mine.prefab` and `Arena Wrecks.prefab` again. It asks first, because changes made by hand in the prefabs are lost. Materials and scenes stay.
- **Add missing scenes** makes the scene of an arena that has none, and puts it in the build settings. The player can then choose it.
- The other two entries only set the fog and the sky of the open scene.

Both arenas have been flown in Unity, in the versions that are here. `WreckTests.cs` and `ArenaTests.cs` repeat the most important flights.

| File | Content |
| --- | --- |
| `arena-mine.fbx`, `arena-wrecks.fbx` | Metres, Y up, scale 1, north is -Z |
| `arena-*-light.png` | Colour and light together, 4096 x 4096. Shown unlit, without mipmaps |
| `arena-wrecks-sky.png` | Evening sky, for the Skybox/Panoramic shader |

## Parts of a model

| Name | Use |
| --- | --- |
| `Static_*`, `Storm`, `Cloud` | What you see, with the light texture. Ships hide in clouds: their collider, on the layer Ignore Raycast, stops nothing but the sight of the Cargo |
| `Neon*`, `Lava` | Plain bright colours. They need Bloom in the scene's Volume. `NeonRed` marks the edge of the wrecks: beacons just behind the invisible wall and bars above its lid |
| `Collider_Walls` | Walls, rocks, wrecks |
| `Collider_Floor` | The deadly floor: lava or storm. In the wrecks it stops a little behind the invisible edge |
| `Collider_Limit` | Wrecks only: the invisible edge of the arena, 725 m from the centre. It closes like a dome from 120 m up, and its top is at 300 m. Hitting it costs no Hull |
| `PointA_1` to `PointA_6` | Hidden cargo spots. The wrecks also have `PointA_7` and `PointA_8`, on the upper and lower floors of the giant wreck in the middle |
| `PointB_1`, `PointB_2` | Delivery points |
| `TeamStart_1`, `TeamStart_2` | Orange and blue starts, equally far from every point above (gap of 2.5% at most) |
| `TeamStart_3`, `TeamStart_4` | Green and violet starts, for the modes with more teams. Not in the models: `ArenaPrefabs` adds them |

The simulation finds places through marker components (AD-12), so turn the named empties into those components in `ArenaPrefabs.cs`.

## Which delivery point goes with which cargo spot

One of the two delivery points is always close to the cargo. Use the far one:

| Cargo spot | Mine | Wrecks |
| --- | --- | --- |
| `PointA_1` | `PointB_2`, 1427 m | `PointB_1`, 802 m |
| `PointA_2` | `PointB_1`, 1474 m | `PointB_2`, 886 m |
| `PointA_3` | `PointB_1`, 1384 m | `PointB_1`, 610 m |
| `PointA_4` | `PointB_1`, 822 m | `PointB_2`, 529 m |
| `PointA_5` | `PointB_1`, 843 m | `PointB_1`, 481 m |
| `PointA_6` | `PointB_2`, 1098 m | `PointB_1`, 959 m |
| `PointA_7` | | `PointB_2`, 511 m |
| `PointA_8` | | `PointB_2`, 601 m |

## Flying through the wrecks

- The fast loop is a plain circle low over the storm: 624 m from the centre, 108 m below the middle height, 3.9 km long. The closest wall or floor is about 44 m away, so a dash can be held all the way round.
- The middle is dense: a giant wreck with ten rooms on two floors (teal doors upstairs, violet doors downstairs), two hollow rings, stacks of containers, open frames and two wide galleries.
- The seven numbered ducts are for small, slow moves: 17 m wide, and open from end to end for a ball of 10 m across.

## Make them again

Needs Python 3.13 with `bpy`, `numpy`, `scipy` and `pillow`. From `source/`, for `mine` or `wrecks`:

```
python check.py mine            # size, leaks, equal distances, hidden cargo
python check_tubes.py           # wrecks: how wide a ship every duct lets through
python check_flat.py wrecks     # plates in the same plane, which would flicker
python check_loop.py            # wrecks: room and turns of the best fast loop
python tour.py mine out         # guided flight of the web visit
python bake.py mine out 4096 20 # light, about 15 minutes on 4 cores
python export.py mine out       # Unity and web files
```
