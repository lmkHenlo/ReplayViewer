# Replay Viewer

[![license](https://img.shields.io/badge/license-MIT--0-blue.svg?style=flat-square)](LICENSE)
[![standard-readme compliant](https://img.shields.io/badge/readme%20style-standard-brightgreen.svg?style=flat-square)](https://github.com/RichardLitt/standard-readme)

A BepInEx 5 mod for Super Battle Golf that records the matches you play and plays them back offline, forward or in reverse.

> **This is a beta (0.1.0-beta.2).** Things can still go wrong or change, and a later version may not read replays made with this one. Made for game version 1.5.1-868.

It records every match you play to `BepInEx/Replays`, whether you host or join. Only you need the mod, and nothing is sent to anyone. **Replays** in the main menu lists them (see [The list of replays](#the-list-of-replays)).

In a replay, players, balls, carts, tees, the flag, item boxes, hazards, traffic, ice and items move as they did, forward or in reverse, from 0.25x to 4x. You see it through your own camera, any other player's, or one that you fly (see [Views](#views)). Your own view has what was on your screen: crosshairs and lock-on marks, the swing meter, item slots, tints and flashes. When you follow another player, you see their item slots, swing meter and crosshair (see [What is on the screen](#what-is-on-the-screen)). Footprints, hits, explosions, smoke and fire play in both directions, and the texts over heads are there in the language you played in. You can jump from one event of a hole to the next: hits, knockouts, falls, deflected balls, finishes, and who joined or left. Esc goes back to the list.

A replay holds the names and the small profile pictures of everyone in the match, so whoever you give one to gets those as well. It also holds who did what to whom, what everyone had in their item slots, and the quick chat messages you saw. What people type or say is never saved, and neither are account numbers.

## Install

You need [BepInExPack 5.4.2305](https://thunderstore.io/c/super-battle-golf/p/BepInEx/BepInExPack/) for Super Battle Golf.

- **r2modman:** download `lmkHenlo-ReplayViewer-0.1.0-beta.2.zip` from the [releases](https://github.com/lmkHenlo/ReplayViewer/releases). In your profile, open Settings, pick **Import local mod** and choose the zip. r2modman shows it as 0.1.0, as it knows no betas.
- **By hand:** put `ReplayViewer.dll` from the zip into `BepInEx/plugins`.

The settings are in `BepInEx/config/com.lmkhenlo.replayviewer.cfg` once the game has run with the mod. Removing the mod leaves your replays in `BepInEx/Replays`.

## What isn't in the beta yet

- Sound. Replays are silent.
- The finished viewer: a timeline to click on, a row of players and a list of events. For now there are plain buttons at the bottom of the screen, and keys.
- A window to change options and keys in the game. They are in the settings file.
- Names above players. `ShowNames` does nothing yet.
- Trails while a replay runs in reverse.

## If something goes wrong

Open an [issue](https://github.com/lmkHenlo/ReplayViewer/issues) and say what you did and what you saw. `BepInEx/LogOutput.log` helps most. With `Reports` on, the mod also writes reports about each match and replay to `BepInEx/Replays/reports`. A replay file has everyone's names and pictures in it, so think before you post one.

## The list of replays

**Replays** is above Settings in the main menu. If another mod adds a button there too, all of them move closer together.

Pinned replays come first, then the newest. **All**, **Hosted** and **Joined** at the left pick which ones you see. A click selects a replay, and a double click watches it. When you leave a replay, the list is as you left it.

The four squares at the bottom left change the colors of the list: Graphite, Cream, Charcoal and Light gray. Cream shows the main menu's scenery behind it. `ReplayListColors` in the settings does the same, and a change there shows at once.

| Button | What it does |
| --- | --- |
| Watch | Plays the replay |
| Pin, Unpin | Keeps it until you delete it, at the top of the list |
| Edit note | Lets you type a note of up to 280 letters in the row. Enter or a click elsewhere saves it, and Esc doesn't |
| Delete | Asks once, then deletes the file for good |
| Open folder | Opens `BepInEx/Replays` |
| Back | Closes the list, as Esc does |

A replay in duller colors can't be watched, and its row says why: the file is damaged or from a newer version of the mod, or your version of the game has none of its holes. A tag next to the name says that a replay isn't whole, or was made with another version of the game. With a controller you can go through the list, watch, pin, delete and change the colors, but typing a note takes a keyboard.

## How many replays are kept

The newest 99 are kept. When a match has been saved, the oldest replays over that number are deleted, along with any check reports about them. `ReplaysToKeep` sets the number, and 0 keeps all of them. Lowering it does nothing until the next match is saved.

- Only replays that were recorded on this computer count, and only those are deleted. Partial ones are among them.
- Pinned replays, and replays that somebody gave you, don't count and are never deleted. Neither are files that can't be read, or whose description is damaged.
- The mod knows its own replays by their names and start times in `BepInEx/Replays/recorded-here.txt`. If you rename a replay, it counts as somebody else's and stays. Without that file nothing is deleted.
- The log says which replays were deleted, and which couldn't be.

## Views

A replay opens on what you saw. From there you can go to any other view while it plays, and the camera glides from one to the next.

| View | What it shows |
| --- | --- |
| Your own | Your camera exactly as it was, with what was on your screen |
| Another player's | Their camera, rebuilt from how they moved and aimed, as the game never sends it. While they aim it looks where they looked. When they run it looks where they run, which is off when they run to the side. Standing still it is a guess. The scope of a railgun doesn't show |
| Third person | The same player, with a camera that you turn around them |
| Ball | The same around their ball |
| Free camera | A camera that floats anywhere, even through walls. `FreeCameraSoftness` sets how much it floats, and 0 makes it follow the keys and the mouse exactly |

### What is on the screen

| | Your view | Another player's | Third person and ball | Free camera |
| --- | --- | --- | --- | --- |
| Texts over heads | Yes | Yes | Yes | Yes |
| Item slots, swing meter | As you saw them | Theirs | Those of the player you follow | No |
| Crosshair | As you saw it | Theirs, for what they aim | No | No |
| Lock-on marks | As you saw them | No | Only yours | No |
| Tints, flashes and the old television | As you saw them | No | No | No |
| Wind at the top left (`ShowWind`) | Yes | Yes | Yes | Yes |
| Bar toward the hole (`ShowProgressBar`) | Yes | Yes, with their strokes | Yes, with the strokes of the player you follow | Yes, without strokes |
| Distance markers (`ShowDistanceMarkers`) | Flag and ball | Flag and their ball | Flag and ball; from the ball only the flag | Flag |
| Line of a shot (`ShowShotPreview`) | As you saw it | No | Only yours | No |

The last four are off until you turn on their setting. The swing meter always has its own wind.

While you were out of a hole and watched somebody, your screen was about them. Your own view shows it like that; in third person you have your own items then, and no meter.

### What replays don't show

The game never sends some things about other players, so a replay can't have them:

- On another player's swing meter, the flag and the marks of the ground ahead.
- What they locked on to, and the line of their shots.
- Whether a storm or a wall could go where they pointed: the crosshair always looks as if it could.
- The scope of their railgun.
- That their fireball charges, when an airhorn set it off: its crosshair stays as it is.

### Mouse and keys

While the buttons show, the mouse is a pointer. Press N to hide them, and it turns the camera, as far as in a match. A click on the match lets go of the player: the free camera starts exactly where the view was. If the player leaves, so it does by itself. While they are only hidden, such as before they come back on the course, the camera waits.

| Key | What it does |
| --- | --- |
| Space | Between the player's view and third person |
| V | Between the player and their ball |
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
| Esc | Back to the list of replays |

All but Esc can be changed in the mod's settings. The places you save are in `BepInEx/Replays/camera-spots.txt`, a line for each.

## Building

- Windows: `pwsh ./build.ps1` (PowerShell 7). Pass `-GameDir` or `-BepInExCore` if yours are elsewhere.
- Linux or macOS with the .NET 8 SDK: `./build.sh`. `./dev.sh test` runs the tests and `./dev.sh check` confirms the game still has what the mod uses. Set `MANAGED` and `BEPINEX_CORE` to the game's `Managed` folder and BepInEx's `core` folder.

## Credits

The mod's icon uses the [Video](https://fontawesome.com/icons/video) icon from [Font Awesome Free](https://fontawesome.com) 7.3.1 by Fonticons, Inc., licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). It was recolored and put on a background.

## License

[MIT-0](LICENSE) © 2026 lmkHenlo
