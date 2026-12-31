# Development and verification

## Build

Use a 64-bit PowerShell session in this checkout. `build.ps1` compiles the WinForms executable with the .NET Framework compiler, embeds the selected PNGs and icon and writes a single `Antcol.exe`. When the desktop copy is running, the new build stays in `artifacts` until the next build with the app closed.

| Command | Scope |
| --- | --- |
| `.\build.ps1 -Test` | Offline simulation, saves, recovery, food, winter, incidents and two accelerated years |
| `.\build.ps1 -Preview` | Seeded scene and UI captures under `artifacts` |
| `.\build.ps1 -WeatherTest` | Two public requests using the Stockholm example |
| `.\build.ps1 -DesktopTest` | Temporarily attaches a wallpaper, shows the overlay, exercises feeding and Escape, then disposes and reconnects the app's own wallpaper surface |
| `.\build.ps1 -RebuildIcon` | Regenerates the icon from the vector mark |

The switches can be combined. Run desktop checks with the normal instance closed and the desktop available. The integration test takes focus briefly. Test saves use isolated folders in `artifacts`. No test requests the device location.

## Implementation

- `Program.cs` owns the timer, notification icon, two views and single-instance events. Elapsed time comes from the Windows unbiased interrupt clock. An unexpected gap of 15 seconds or more is discarded. The simulation never calculates elapsed time from the date of the save.
- `Desktop.cs` attaches a nonactivating child beneath the icon view. It checks the current shell window and display bounds and can recreate the child. The app uses Explorer implementation details. Shell changes may require updates.
- `Nest.cs` defines center lines shared by workers and excavation. Distances to common junctions are precomputed. `Terrain.cs` rasterizes only the portion of the map where excavation is possible. `Scene.cs` draws articulated ants and atmospheric effects over the cached terrain.
- `Colony.cs` tracks individual workers, reservations, returning loads, food and excavation. A unit leaves a surface pile at pickup and reaches storage only when the carrier arrives. Digging and incubation use active seconds and slow down in the cold.
- `Events.cs` samples one eligible risk at a time, excluding the previous type. The 26 scenarios share six response systems covering roofs, flooding, entrances, trails, heat and food stores. Protection wears down over 40 active days.
- `Defence.cs` assigns up to eight positions at an attack. Travel and contact precede combat. A successful hunt places a recoverable food source on the surface or in a room. `Nursery.cs` keeps egg inventories and reconstructs initial roles for older saves.
- `Interaction.cs` handles clicks and drags on the scene. The gesture is bound to the incident present on mouse-down. A newly rolled warning can be viewed after a jump or left to resolve during the next one.
- `Storage.cs` flushes a temporary file before replacing the main save and retaining a backup. `Weather.cs` ignores stale responses when the selected place changes. Simulated presets work without network calls.
- `Overlay.cs` uses the very same colony instance as the wallpaper. Its controls are confined to the interactive window. Switching away for a couple of seconds returns to wallpaper mode.

## Interpreting the checks

After building the tests, run `artifacts\Checks.exe patrol` for the targeted brood, defence and gesture checks. The `week=PATH` argument reads a supplied save and runs 168 jumps in memory without intervention. The regular suite includes 24 fresh colonies per feeding schedule using 30-second steps.

The two-year run uses five-minute steps. It checks population bounds, incident spacing, recovery and tunnel reuse. It approximates individual movements. Fine-grained delivery tests run separately. Neither run measures the resources consumed by eight real hours of continuous desktop use.

For a real desktop check, open Antcol, observe icons above the wallpaper, then open a file and try a desktop context menu. Open the ant icon, place food and press Escape during a delivery. Check the tray after an Explorer restart, scaling changes and a sleep cycle. Inspect the process in Task Manager with the desktop visible, fully covered and with the interactive view open. Record private bytes and working set separately, especially when comparing different display resolutions.

## Public contributions

Use generated test colonies when sharing screenshots. Keep saves, location data, machine-specific paths, test outputs and credentials local. The repository tracks only project source, selected scenery, the vector icon, public docs and reproducible test tools.
