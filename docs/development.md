# Development and verification

## Build

Use a 64-bit PowerShell session in this checkout. `build.ps1` compiles the WinForms executable with the .NET Framework compiler, embeds the selected PNGs and icon and writes a single `Antcol.exe`. When the desktop copy is running, the new build stays in `artifacts` until the next build with the app closed.

| Command | Scope |
| --- | --- |
| `.\build.ps1 -Test` | Offline simulation, reset, weather privacy, saves, recovery, food, winter, incidents and two accelerated years |
| `.\build.ps1 -Preview` | Seeded scene and UI captures under `artifacts` |
| `.\build.ps1 -WeatherTest` | Two public requests using the Stockholm example |
| `.\build.ps1 -DesktopTest` | Checks Explorer layer order, switches wallpaper off and on, exercises feeding and Escape, then tests reconnection and the saved off setting across restarts |
| `.\build.ps1 -RebuildIcon` | Regenerates the icon from the vector mark |

After a test build, run `artifacts\Checks.exe reset privacy` to exercise the confirmation dialog, failed writes, recovery, local weather consent and cancellation. The tests use disposable colonies and simulated weather requests.

The switches can be combined. Run desktop checks with the normal instance closed and the desktop available. The integration test takes focus briefly. Test saves use isolated folders in `artifacts`. No test requests the device location.

## Implementation

- `Program.cs` owns the timer, notification icon, two views and single-instance events. Elapsed time comes from the Windows unbiased interrupt clock. A reset pauses the simulation for confirmation. The app switches colonies only when the new save succeeds, discards the old terrain cache and cancels outstanding weather requests. An unexpected gap of 15 seconds or more is discarded. The simulation never calculates elapsed time from the date of the save.
- `Desktop.cs` attaches a nonactivating child beneath the icon view. On a raised desktop it requests the separate Explorer backdrop and verifies that the Antcol layer is between the icons and that backdrop. The app retries only while wallpaper is enabled. Explorer implementation details may change.
- `Nest.cs` generates center lines from a saved seed independent of the simulation clock. Branches join existing passages and share their exact points up to each fork. Old saves transfer workers by fractional route progress. Rebuilding changes only the terminal gallery. `Terrain.cs` caches the carved map and `Scene.cs` draws the workers over it.
- `Stones.cs` reserves the large rocks across all three habitats, so switching landscapes keeps the same nest. If the soil textures or their crop change, update the stone outlines in 1600 × 900 scene coordinates. The `ground` checks compare rendered stone surfaces before and after excavation and verify that daylight and night leave the same pixels below ground.
- `Surface.cs` shapes the turf from the layout seed. `Colony.Surface` adds the changing banks and gives ants, food, weather and light a common ground level. `Meadow.cs` caches the mound separately. `Roots.cs` draws a branching root along the reinforced chamber wall.
- `Motion.cs` spaces workers along shared trails and adjusts their strides on slopes. Each worker has a separate rhythm driven by the colony clock. Turns and antenna movements stop on pause. Simulation steps longer than one second use average travel speeds.
- `Ground.cs` models walking conditions, entrance runoff, puddles and soil saturation. `Water.cs` follows a downhill route through open passages. Saturation of 60% makes groundwater seepage eligible on the shared incident clock. It must fall below 22% before another seepage incident can occur. A flash flood is a separate storm hazard.
- `Colony.cs` tracks individual workers, reservations, returning loads, food and excavation. A unit leaves a surface pile at pickup and reaches storage only when the carrier arrives. Digging and incubation use active seconds and slow down in the cold.
- `Events.cs` samples one eligible risk at a time, excluding the previous type. The 26 scenarios share six response systems covering roofs, flooding, entrances, trails, heat and food stores. Protection wears down over 40 active days.
- `Defence.cs` assigns up to eight positions at an attack. Travel and contact precede combat. A successful hunt places a recoverable food source on the surface or in a room. `Nursery.cs` keeps egg inventories and reconstructs initial roles for older saves.
- `Interaction.cs` handles clicks and drags on the scene. The gesture is bound to the incident present on mouse-down. A newly rolled warning can be viewed after a jump or left to resolve during the next one.
- `Storage.cs` flushes a temporary file before replacing the main save. Normal saves retain a recovery copy. A confirmed reset skips rotation and clears the previous recovery slot after the new primary is in place. `Weather.cs` ignores stale responses when the selected place changes. Simulated presets work without network calls.
- `Overlay.cs` shares the colony instance with the wallpaper. Only the interactive window has a taskbar button. A second launch passes foreground permission to the same executable when possible. The controls wait up to 12 seconds for initial focus and hide two seconds after you switch away.

## Interpreting the checks

After building the tests, run `artifacts\Checks.exe patrol` for the targeted brood, defence and gesture checks. Use `artifacts\Checks.exe ground` for seeded layouts, migration, walking speed, runoff rendering, wet spells and drainage. The `week=PATH` argument reads a supplied save and runs 168 jumps in memory without intervention. The regular suite includes 24 fresh colonies per feeding schedule using 30-second steps.

The two-year run uses five-minute steps. It checks population bounds, incident spacing, recovery and tunnel reuse. It approximates individual movements. Fine-grained delivery tests run separately. Neither run measures the resources consumed by eight real hours of continuous desktop use.

For a real desktop check, open Antcol, observe icons above the wallpaper, then open a file and try a desktop context menu. Open the ant icon, place food and press Escape during a delivery. Check the tray after an Explorer restart, scaling changes and a sleep cycle. Inspect the process in Task Manager with the desktop visible, fully covered and with the interactive view open. Record private bytes and working set separately, especially when comparing different display resolutions.

## Public contributions

Use generated test colonies when sharing screenshots. Keep saves, location data, machine-specific paths, test outputs and credentials local. The repository tracks only project source, selected scenery, the vector icon, public docs and reproducible test tools.
