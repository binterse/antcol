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

Look for the pale green ant near the clock, including the hidden icons under the arrow. The first launch starts the wallpaper quietly. Click the ant or launch the executable again to open the interactive view. Press **Esc** to return to work. Right-click the ant for shortcuts, pause and exit. Antcol does not install a startup task or change the Windows wallpaper setting.

| Control | What happens |
| --- | --- |
| **Feed** | Click in the grass or sky. A crumb lands at ground level. Follow the workers carrying it back. |
| **Help** | During an incident, click the rescue action near the affected area. The ants also handle emergencies on their own. |
| **Habitat** | Choose meadow, woodland or dunes. Pick simulated weather or a town. Switch eco mode or pause the colony. |
| **Journal** | Check excavation, food, moisture, recent losses and repairs. |
| **Esc** | Hide the controls. Deliveries and excavations continue in the same colony. |

To open the controls immediately, run `.\Antcol.exe --open`. To stop a running copy before rebuilding, run `.\Antcol.exe --exit` and wait for the ant icon to disappear. Only one instance runs per Windows session.

## How the colony lives

- Growth takes active hours, days and weeks. Food also appears naturally. In winter, the ants move deeper, eat less and work slowly. Food shortages can kill every worker. The queen always survives and can start again from her reserves.
- Completed chambers increase the population the nest can support. Available food and crowding slow reproduction. The colony has room for at most 88 workers. An unoccupied outer tunnel can fill in and be dug out again.
- There are 24 possible incidents. They share one random timer and require suitable local conditions. At least **72 active hours** must pass after recovery before another can occur. Severe losses prompt the colony to build protective structures before it expands. The journal records what happened.
- The model is designed for quiet observation. Its timescales and survival rules are gameplay choices.

## Weather and privacy

Simulated weather is the default and works offline. Under **Habitat → Local weather**, search for a place, choose Stockholm, or use **My location**. The location button explains what will be shared before it requests a single reading from Windows. You can always type a town instead.

Search terms go to the [Open-Meteo geocoding service](https://open-meteo.com/en/docs/geocoding-api). A weather request sends latitude and longitude rounded to two decimal places. Updates run about every 15 minutes. A star beside the temperature flags stale weather. Selecting a simulated preset clears the active location and stops further weather requests. The preceding local backup may retain the prior selection.

Weather data comes from [Open-Meteo](https://open-meteo.com/) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Antcol converts the model data to game conditions. Actual conditions may vary. Check the [service terms](https://open-meteo.com/en/terms) before commercial deployment.

The save lives in `%LOCALAPPDATA%\Antcol\colony.json` with a previous version in `colony.json.bak`. Antcol saves periodically, on leaving the interactive view and on normal exit. The colony clock runs only while the app runs and Windows is awake. Closing the app for a weekend leaves the colony at the same age.

## Resource use and compatibility

The default eco mode caps wallpaper redraws. When other windows cover the desktop the simulation continues while drawing sleeps. The renderer releases its scene buffers after eight seconds of coverage. One set of workers, paths and supplies serves both views.

The wallpaper targets the primary screen. Its composition is designed around a 16∶9 display. It uses Explorer's desktop window hierarchy, which can vary across Windows versions. If no suitable layer is available, the app leaves the existing wallpaper visible, retries in the background and keeps the interactive view accessible. The app is an unsigned desktop prototype.

See [development and verification](docs/development.md) for the architecture, tests and reproducible previews.

## License

[MIT](LICENSE). The scenery was generated for this project. The terrain cutaways, moving ants, weather and interface are rendered in code. The external weather service has its own terms.
