# Antcol

A small ant colony lives behind your Windows desktop icons. Watch the workers find seeds, dig into the soil and carry their young to shelter as the weather changes. Open the interactive view to leave food, lend a hand or read the colony journal.

![Antcol in the meadow with the interaction toolbar open](docs/preview.jpg)

## Run on Windows

Antcol targets 64-bit Windows 11 with the .NET Framework 4.8 runtime, Windows PowerShell and Windows metadata installed. The build uses the C# compiler included with the framework. No package downloads or administrator rights are needed.

Download the source ZIP from **Code → Download ZIP** and extract it, or clone this repository. Open PowerShell in its top-level folder and run

```powershell
.\build.ps1
.\Antcol.exe
```

Starting Antcol opens the controls. Use the **Desktop wallpaper** switch at the lower left. It starts on and remembers your choice. Press **Esc** to close the controls, then **Win + D** to see the living nest behind the icons on your primary screen. Press **Win + D** again to restore your windows.

Click the pale green ant near the clock to reopen Antcol. It may be under the hidden icons arrow. Right-click it to toggle the wallpaper, pause, or exit. Turning off the wallpaper reveals your Windows background while the colony keeps running. Exiting Antcol stops the simulation and removes its wallpaper. Antcol leaves the Windows wallpaper setting and startup programs alone.

| Control | What happens |
| --- | --- |
| **+1 hour** | Advance 3,600 seconds. A new incident gives three running seconds of warning after the jump. Jump again during a warning or emergency to let the ants handle it. Pause is preserved. |
| **Feed** | Click in the grass or sky. A crumb lands at ground level. Follow the workers carrying it back. |
| **Click** | Strike an attacker, free a trapped ant marked in orange or assist at a damaged chamber. Intervention is optional. |
| **Drag** | Pull a leaf, branch or rock clear, or drag an intruder away. A live intruder driven off leaves no food. |
| **Habitat** | Choose meadow, woodland or dunes. Pick simulated weather or a town. Switch eco mode or pause the colony. |
| **Journal** | Check excavation, food, moisture, recent losses and repairs. |
| **Reset colony** | Start over with 24 workers and five rooms. Select **Reset colony** again to replace your ants, tunnels and journal. This cannot be undone. **Cancel** or **Esc** keeps the current colony. |
| **Exit Antcol** | Save and quit the simulation. The same command is available from the tray icon. |
| **Esc** | Hide the controls. Deliveries and excavations continue in the same colony. If the reset dialog is open, Esc cancels the reset instead. |

A reset keeps the landscape, wallpaper and Eco settings. It turns off local weather and clears the previous recovery copy. Older exported saves are separate. To update an older nest, exit the old version and open the new one. Its tunnels will curve around the mapped stones automatically.

Use `.\Antcol.exe --background` to start quietly with your saved wallpaper choice. Launching the executable again or using `--open` shows the controls. To stop a running copy before rebuilding, run `.\Antcol.exe --exit` and wait for the ant icon to disappear. Only one instance runs per Windows session.

## How the colony lives

- Workers extend a tunnel only when they reach its end. They carry soil to the surface and build banks that slow flash flooding. Wind and rain erode the banks.
- Each colony has its own winding shafts and side passages. Workers can branch off partway along a tunnel. Once the nest is full, an old gallery periodically closes to new traffic. When it empties the ants dig a new route. Older saves get a new layout once, retaining chamber numbers, workers, loads and progress.
- Temperature, wind and rain change walking speed immediately. Deep rooms shelter the ants, while mud and standing water slow them down. Check **Journal** for surface pace relative to a mild day and soil saturation.
- Rain and thawing snow trickle down a sloping passage and pool at the bottom. Puddles subside over minutes. The ground can stay wet for hours between showers. Prolonged saturation can cause groundwater flooding in the lowest chambers. Workers move the brood uphill and build a barrier after a flood. Ordinary runoff does not consume an incident.
- Successful foragers leave a scent at food sources. Other workers follow stronger scents first. Rain washes the scent away faster.
- Workers carry pale eggs from the queen to the nursery. Heat, cold and flooding can force them to relocate the brood. Only eggs delivered to a safe chamber can hatch.
- Soldiers have copper heads and larger jaws. Roughly one in ten ants is a soldier. Only soldiers can attack, and up to eight can reach a threat at once. A defeated insect becomes a food pile where it fell, even inside a chamber. Workers carry portions back to the pantry. Larger animals such as toads are driven away.
- Growth takes active hours, days and weeks. Food also appears naturally. In winter, the ants move deeper, eat less and work slowly. Food shortages can kill every worker. The queen always survives and can start again from her reserves.
- With all 32 chambers open, the nest supports 264 ants, or up to 384 with extra food. Each player-provided portion carried home gives the nursery 2.4 hours of extra nutrition, up to 36 hours in reserve. When capacity falls, existing ants live on. Check the Journal for capacity and remaining nutrition.
- In simulated weather, the clock starts at 06:00. Trails quieten at night and fireflies emerge on mild evenings. Scouts sometimes find aphid honeydew or a fallen beetle. Local weather uses the reported day/night setting.
- There are 26 incident types. Population, activity, recent feeding and weather influence the rate and which incidents are possible. Expect roughly ten per active week with considerable variation and at least three simulated hours after each recovery. A quiet first two hours lets a new nest establish itself.
- A centipede can overwhelm the first patrol. In a mature nest, a rare deep collapse can isolate all but a small group near the queen. Survivors can rebuild. The journal records losses and repairs. Pending incidents, patrols, brood and the countdown survive saving and reopening.
- The model is designed for quiet observation. Its timescales and survival rules are gameplay choices.

## Weather and privacy

Every launch starts with simulated weather and works offline. Under **Habitat → Local weather**, search for a town, choose Stockholm, or select **My location → Use this session**. Only this last option requests a location reading from Windows.

Search terms go to the [Open-Meteo geocoding service](https://open-meteo.com/en/docs/geocoding-api). A weather request sends latitude and longitude rounded to two decimal places. Updates run about every 15 minutes and can continue while paused or hidden. Select **Habitat → Simulated** to clear the active location and stop updates. New saves omit location and consent. The app ignores these fields in older saves and recovery files, which may still contain them.

Weather data comes from [Open-Meteo](https://open-meteo.com/) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Antcol converts the model data to game conditions. Actual conditions may vary. Check the [service terms](https://open-meteo.com/en/terms) before commercial deployment.

The save lives in `%LOCALAPPDATA%\Antcol\colony.json` with a previous version in `colony.json.bak`. Antcol saves periodically, on leaving the interactive view and on normal exit. The colony clock runs only while the app runs and Windows is awake. Closing the app for a weekend leaves the colony at the same age.

## Resource use and compatibility

The default eco mode caps wallpaper redraws. When other windows cover the desktop the simulation continues while drawing sleeps. The renderer releases its scene buffers after eight seconds of coverage. One set of workers, paths and supplies serves both views.

The wallpaper targets the primary screen. Its composition is designed around a 16∶9 display. It uses Explorer's desktop window hierarchy, which can vary across Windows versions. If no suitable layer is available, the app leaves the existing wallpaper visible, retries in the background and keeps the interactive view accessible. The app is an unsigned desktop prototype.

See [development and verification](docs/development.md) for the architecture, tests and reproducible previews.

## License

[MIT](LICENSE). The scenery was generated for this project. The terrain cutaways, moving ants, weather and interface are rendered in code. The external weather service has its own terms.
