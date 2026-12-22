# Replay Viewer

A BepInEx 5 mod for Super Battle Golf that records the matches you play and plays them back offline, forward or in reverse.

It is in development: it does not record or play anything yet.

## Building

- Windows: `pwsh ./build.ps1` (PowerShell 7). Pass `-GameDir` or `-BepInExCore` if yours are elsewhere.
- Linux or macOS with the .NET 8 SDK: `./build.sh`. `./dev.sh test` runs the tests and `./dev.sh check` confirms the game still has what the mod uses. Set `MANAGED` and `BEPINEX_CORE` to the game's `Managed` folder and BepInEx's `core` folder.
