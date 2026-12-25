# Replay Viewer

A BepInEx 5 mod for Super Battle Golf that records the matches you play and plays them back offline, forward or in reverse.

It is in development: it records every match you play to `BepInEx/Replays`. F9 on the main menu opens the newest replay: players, balls, carts, tees, the flag, item boxes, hazards, traffic, ice and thrown and held items move as they did, forward or in reverse, seen through your own camera or any other (see [Views](#views)), with plain buttons at the bottom of the screen. What was on your screen is there in your own view: crosshairs and lock-on marks, the swing meter, item slots, wind, tints and flashes. The bar toward the hole with everyone's profile picture, distance markers and the line of a shot can be switched on in the settings. The texts that popped up over heads are there in the language you played in. Footprints, hits, explosions, smoke, fire and all other particles play in both directions too; trails are only drawn forward. Effects have their team's colours, swings look as strong as they were, and a player's own effect for holing out goes off at the hole. Comma and period go to the previous and the next event of a hole, 5 seconds before you see it whichever way the replay runs, and a line says what is coming: hits, knockouts, falls, deflected balls, finishes, and who joined or left. Older replays play with what they have: without events and texts over heads from before those were saved, without effects from before those were recorded, with every effect in its standard colours from before team colours were, without most of what was on your screen from before that was, and with coloured dots from before pictures were. Esc goes back.

A replay holds the names and the small profile pictures of everyone in the match, so whoever you give one to gets those as well. It also holds who did what to whom, and the quick chat messages you saw. What people type or say is never saved, and neither are account numbers.

## Views

A replay opens on what you saw. From there you can go to any other view while it plays, and the camera glides from one to the next.

| View | What it shows |
| --- | --- |
| Your own | Your camera exactly as it was, with what was on your screen |
| Another player's | Their camera, rebuilt from how they moved and aimed, as the game never sends it. While they aim it looks where they looked. When they run it looks where they run, which is off when they run to the side. Standing still it is a guess. The scope of a railgun doesn't show |
| Third person | The same player, with a camera that you turn around them |
| Ball | The same around their ball |
| Free camera | A camera that floats anywhere, even through walls. `FreeCameraSoftness` sets how much it floats, and 0 makes it follow the keys and the mouse exactly |

While the buttons show, the mouse is a pointer. Press N to hide them, and it turns the camera, as far as in a match. A click on the match lets go of the player: the free camera starts exactly where the view was. If the player leaves, so it does by itself. While they are only hidden, such as before they come back on the course, the camera waits.

| Key | What it does |
| --- | --- |
| Space | Between the player's view and third person |
| B | Between the player and their ball |
| F1 to F12 | Watch a player; F1 is you |
| Z, X | The previous or next player, in the same kind of view |
| Left or right click on the match | Let go of the player and fly |
| W, A, S, D, Q, E | Fly ahead, left, back, right, down and up |
| Shift, Ctrl (hold) | Fly four times as fast, or a quarter as fast |
| 0 | To the hole |
| Ctrl+1 to Ctrl+9, 1 to 9 | Save the place of the camera, and go back there, in any replay of that hole |
| H (hold) and the wheel | Zoom, in all views but your own. H twice ends it |
| Ctrl+P | Pause or play |
| R | Forward or reverse |
| Wheel, or Up and Down | The speed, from 0.25x to 4x |
| Left, Right | 5 seconds back or ahead, or 20 with Shift |
| Comma, Period | The previous or next event |
| N | Hide or show the buttons |
| A side button of the mouse (hold) | Cut to the next view instead of gliding there |
| Esc | Back to the menu |

All but Esc can be changed in the mod's settings. The places you save are in `BepInEx/Replays/camera-spots.txt`, a line for each.

## Building

- Windows: `pwsh ./build.ps1` (PowerShell 7). Pass `-GameDir` or `-BepInExCore` if yours are elsewhere.
- Linux or macOS with the .NET 8 SDK: `./build.sh`. `./dev.sh test` runs the tests and `./dev.sh check` confirms the game still has what the mod uses. Set `MANAGED` and `BEPINEX_CORE` to the game's `Managed` folder and BepInEx's `core` folder.
