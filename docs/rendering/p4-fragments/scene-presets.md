# Fragment: scene presets

Changes to merge into `docs/rendering/rendering-architecture.md`.

## New rows for the top Decisions table

Append after the last row.

| Topic | Decision | Reason |
|---|---|---|
| Scene preset freeze | A scene preset pauses world time and freezes the player. `Game` skips the player controller's update and fixed update, so input, physics, and gravity never move the camera. | A frame-for-frame comparison across renderers needs the pose and the time to stay fixed. The player can still unpause time from the atmosphere HUD. |
| Cave preset chamber | The cave preset clears a sealed chamber of air inside a hill when it is applied. | The default world generator is a heightmap with no caves or overhangs, so no seed holds an enclosed space to stand in. |

## New section

Add this subsection at the end of the Backend selection section, before Game renderer seam.

> ### Scene presets
>
> The client accepts `--scene noon|dawn|night|cave|underwater`, a debug option that fixes the world seed, the time of day, and the camera pose so that the legacy renderer and both RHI backends can be compared frame for frame. It combines with any `--renderer` value.
>
> `SceneArguments.Parse` in the client reads `--scene` into a `ScenePreset` from `ScenePresets.All`, or returns null with no flag. A flag with no value or an unknown name throws `ArgumentException` listing the valid names, which `Program.cs` logs through `ProgramLog.InvalidSceneArgument` before exiting.
>
> `ScenePreset(Name, Seed, Hour, Position, Yaw, Pitch)` holds the preset. `Position` is the player entity's position, with the camera 1.6 above it. `Yaw` is in degrees with 0 facing north (-Z) and 90 facing east (+X), as `LocalPlayerController` measures it. `Pitch` is the `FirstPersonCamera` pitch in degrees, positive upward. The optional `ClearedRegion` is an `Aabb` with integer corners and an exclusive maximum whose blocks are set to air when the preset is applied.
>
> Every preset uses seed 42, the seed the client uses without a preset, and faces east, where the sun rises.
>
> | Name | Hour | Position | Yaw | Pitch | View |
> |---|---|---|---|---|---|
> | `noon` | 12:00 | (-23.5, 80, 0.5) | 90 | -15 | From the grass of a hill at y 79, down the slope to a lake that spans x 4 to 50 at z 0, its far shore, and the sky, under the overhead sun. |
> | `dawn` | 5:30 | (-23.5, 80, 0.5) | 90 | -15 | The same view in twilight before sunrise, with the brightest sky ahead. |
> | `night` | 22:00 | (-23.5, 80, 0.5) | 90 | -15 | The same view at night. |
> | `cave` | 12:00 | (-54.5, 64, 0.5) | 90 | -10 | From the west end of a sealed chamber, along its 12-block length to the far wall. `ClearedRegion` is (-56, 64, -4) to (-44, 69, 5), 12 by 5 by 9 blocks of stone under at least 8 blocks of rock, so no sky is visible. |
> | `underwater` | 12:00 | (14.5, 58, 0.5) | 90 | 0 | From 3.4 blocks below the lake's surface at y 63, over a bed at y 54 that falls to y 50 ahead, with the underside of the surface above. |
>
> The Dawn and Night hours match the atmosphere HUD's Dawn and Night buttons. The poses come from the default generator's seed 42 heightmap within 64 blocks of the origin. The lake east of the origin is 12 blocks deep at its center, and the hill west of it is high enough to hold a 5-block chamber under 8 blocks of rock.
>
> With a preset, `Program.cs` generates the world with the preset's seed around the preset's position and passes the preset to `Game`. Without one it generates seed 42 around the origin and passes null. `Game` applies a preset on load.
>
> 1. Spawn the player entity at `Position` with the rotation `LocalPlayerController` applies for `Yaw`, a rotation of `-Yaw` degrees about +Y, and set the camera's `Pitch`. The entity's previous position and rotation equal the spawn pose, so interpolation never moves the camera.
> 2. Call `WorldTime.SetHour(Hour)` and pause world time.
> 3. Set every block in `ClearedRegion` to air.
>
> World streaming follows the player entity's position, so it stays centered on the preset's position. The top Decisions table holds the freeze and the cave chamber.
>
> `WorldTime.SetHour(hour)` sets `Time` so that the clock reads that hour, with 6 AM at the sun angle π. The atmosphere HUD's time buttons call it.
>
> `SceneArgumentsTests` in `tests/SharpCraft.Client.Tests` check that each of the five names returns the preset with that `Name`, that an absent flag returns null, and that a missing or unknown value throws `ArgumentException`. `WorldTimeTests` in `tests/SharpCraft.Engine.Tests/Universe` check that `SetHour` with a Faker hour and minute, at any hour and at hours before 6 AM, under a Faker `DayDurationInMinutes`, gives a `FormattedTime` of that hour and minute and a `NormalizedTime` of the hours since 6 AM over 24.

## Backend selection, Game renderer seam

In the paragraph after the opening sentence, replace

> `Program.cs` builds a `GameSession` (window, world, SDK, mod loader), constructs the renderer from it, and hands both to `Game`.

with

> `Program.cs` builds a `GameSession` (window, world, SDK, mod loader), constructs the renderer from it, and hands both to `Game` with the scene preset or null.

In the paragraph that lists what `Game` owns, replace

> `Game` owns the window events, input, the player and camera,

with

> `Game` owns the window events, input, the player and camera, the scene preset,
