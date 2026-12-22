# Replay Viewer

A BepInEx 5 mod for Super Battle Golf that records the matches you play and plays them back offline, forward or in reverse.

It is in development: it records every match you play to `BepInEx/Replays`. F9 on the main menu opens the newest replay: players, balls, carts, tees, the flag, item boxes, hazards, traffic, ice and thrown and held items move as they did, forward or in reverse, seen through your own camera, with plain buttons at the bottom of the screen. Particles and trails on them are recorded but not shown yet, and other effects, such as explosions, aren't recorded yet. Esc goes back.

## Building

- Windows: `pwsh ./build.ps1` (PowerShell 7). Pass `-GameDir` or `-BepInExCore` if yours are elsewhere.
- Linux or macOS with the .NET 8 SDK: `./build.sh`. `./dev.sh test` runs the tests and `./dev.sh check` confirms the game still has what the mod uses. Set `MANAGED` and `BEPINEX_CORE` to the game's `Managed` folder and BepInEx's `core` folder.
