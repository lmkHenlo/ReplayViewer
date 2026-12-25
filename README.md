# Replay Viewer

A BepInEx 5 mod for Super Battle Golf that records the matches you play and plays them back offline, forward or in reverse.

It is in development: it records every match you play to `BepInEx/Replays`. F9 on the main menu opens the newest replay: players, balls, carts, tees, the flag, item boxes, hazards, traffic, ice and thrown and held items move as they did, forward or in reverse, seen through your own camera, with plain buttons at the bottom of the screen. What was on your screen is there too: crosshairs and lock-on marks, the swing meter, item slots, wind, tints and flashes. The bar toward the hole with everyone's profile picture, distance markers and the line of a shot can be switched on in the settings. The texts that popped up over heads are there in the language you played in. Footprints, hits, explosions, smoke, fire and all other particles play in both directions too; trails are only drawn forward. Effects have their team's colours, swings look as strong as they were, and a player's own effect for holing out goes off at the hole. Comma and period go to the previous and the next event of a hole, 5 seconds before you see it whichever way the replay runs, and a line says what is coming: hits, knockouts, falls, deflected balls, finishes, and who joined or left. Older replays play with what they have: without events and texts over heads from before those were saved, without effects from before those were recorded, with every effect in its standard colours from before team colours were, without most of what was on your screen from before that was, and with coloured dots from before pictures were. Esc goes back.

A replay holds the names and the small profile pictures of everyone in the match, so whoever you give one to gets those as well. It also holds who did what to whom, and the quick chat messages you saw. What people type or say is never saved, and neither are account numbers.

## Building

- Windows: `pwsh ./build.ps1` (PowerShell 7). Pass `-GameDir` or `-BepInExCore` if yours are elsewhere.
- Linux or macOS with the .NET 8 SDK: `./build.sh`. `./dev.sh test` runs the tests and `./dev.sh check` confirms the game still has what the mod uses. Set `MANAGED` and `BEPINEX_CORE` to the game's `Managed` folder and BepInEx's `core` folder.
