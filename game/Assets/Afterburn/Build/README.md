# Android build

The same Unity project builds for Android phones and tablets (landscape, ARM64, IL2CPP).

- Menu: **Afterburn > Build Android APK**, or from a terminal:
  `Unity -batchmode -quit -projectPath game -buildTarget Android -executeMethod Afterburn.Build.Editor.AndroidBuild.Apk`
- Needs the Android Build Support module (SDK, NDK, OpenJDK) in Unity Hub. The APK lands in `game/Builds/Afterburn.apk`.

## Touch controls

On a phone `PlayerControls` also reads `TouchControls`, which gives the same `ShipInput` as a controller:

- Left 40% of the screen: floating stick (steer).
- Rest of the right side: drag to turn, like the mouse.
- Buttons: Dash, Flip, Force Field, Hook, Drop, Engines, Up, Down, Menu (`TouchLayout`).
- Taps still click the model tabs, the arena choice and the panels (`<Touchscreen>/primaryTouch/press` is bound to the click).

Multiplayer is unchanged: a phone plays on the same LAN protocol as a PC.

Not verified yet: it was written without a Unity editor, so open the project, run the EditMode tests
(`TouchTrackerTests`) and try a build on a device.
