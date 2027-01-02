# Replay Viewer

[![License: MIT-0](https://img.shields.io/badge/license-MIT--0-blue.svg)](https://github.com/lmkHenlo/ReplayViewer/blob/v0.1.0/LICENSE)

Replay Viewer records every Super Battle Golf match you play. Open a match again from the main menu and watch it offline, from any player's view, forward or in reverse.

Only you need the mod. It records whether you host or join, and sends nothing to anyone.

Version 0.1.0, made for game version 1.5.1-868.

## What you can do

- **Watch from anywhere:** your own view as it was, any other player's, first person, third person, the ball, or a free camera that you fly through the hole.
- **Go to any moment:** drag the timeline, pause, skip, go in reverse, or change the speed from 0.25x to 4x.
- **Find the good parts:** a list has every hit, knockout, fall and finish. Click one to go to just before it, with the player who did it in view.
- **Hear it, too:** swings, items, the announcer and the rest of the match play at every speed and in reverse. Voice chat is never recorded.
- **Record clips:** one key takes everything off the picture but the match, ready for a program like OBS. The mod doesn't make video files itself.
- **Make it yours:** eight color themes, a window with all options of the viewer, and keys that you can change.

## Install

**With a mod manager:** install Replay Viewer, and start the game modded. BepInExPack comes along by itself.

**By hand:** install [BepInExPack](https://thunderstore.io/c/super-battle-golf/p/BepInEx/BepInExPack/), then put `ReplayViewer.dll` from the download into `BepInEx/plugins`.

## Watch your first replay

1. Play a match. It's recorded by itself.
2. Back in the main menu, click **Replays**, above Settings.
3. Double click a match.
4. Click a player at the top to watch them, or an event at the left to go there.
5. For another hole, click it in the list at the left, then click its start or an event.
6. Everything else is in the bar at the bottom. Keep the mouse on a button to see what it does and which key does the same.
7. Press Esc to go back to the list.

In the list you can also pin a replay, give it a note or delete it.

You need a mouse and a keyboard in a replay. A controller only works in the list.

## Keys

| Key | What it does |
| --- | --- |
| F1 to F12, or Z and X | Watch a player. F1 is you, and Z and X go to the previous and next one |
| Space | Third person, and back to the player's view |
| F | First person, and back |
| V | The ball, and back |
| Click on the match | Let go of the player and fly the free camera |
| W, A, S, D, Q, E | Fly. Shift is faster, and Ctrl is slower |
| T | Keep the free camera on the player you watched last, or let go |
| Hold H and turn the mouse wheel | Zoom, in every view but your own |
| Ctrl+P | Pause or play |
| R | Forward or reverse |
| Mouse wheel, or Up and Down | The speed |
| Left, Right | Skip 5 seconds, or 20 with Shift |
| Comma, Period | The previous or next event |
| N | Hide or show the panels. While they're hidden, the mouse turns the camera in third person, around the ball and in the free camera |
| L | Hide or show the list of events |
| M | Mute or unmute |
| C | The clean picture for recording clips, and back |
| B | The options, where you can change these keys |
| Esc | Back |

F12 also takes a Steam screenshot, unless you change one of the two.

## Good to know

- **How many are kept:** the newest 50. After each match, older ones are deleted for good. Pinned replays and ones from other people never are. To change the number, close the game and set `ReplaysToKeep` in the mod's settings file. 0 keeps all.
- **Disk space:** about 84 MB for an hour of play with 24 players, and less with fewer.
- **Where they are:** in `BepInEx/Replays`, inside your mod manager's profile. **Open folder** in the list takes you there. Deleting the profile deletes them, so copy the ones you want first. A new profile keeps the newest 50 again, so pin what you want to keep.
- **Sharing:** send someone the `.sbgreplay` file. They need this mod, too, and put the file into the same folder before they open the list. A replay holds the names, profile pictures and quick chat messages of the match, so think about who gets it.
- **Off at first:** item slots, the wind, the progress bar, the time, distance markers, the line of your shots, and music. Turn them on in the options (B). The first four show while the panels are hidden.
- **Other players' views:** the game doesn't send where others point their camera, so the mod works it out from how they move and aim. It's close while they aim, and a guess while they stand still.
- **After an update of the game:** some things may stop working until the mod is updated. The mod usually tells you what.

The settings file is `BepInEx/config/com.lmkhenlo.replayviewer.cfg`, once you've started the game with the mod.

## Help and more

Something doesn't work, or you have a question or an idea? Open an [issue on GitHub](https://github.com/lmkHenlo/ReplayViewer/issues). Say what you did and what you saw, and add `BepInEx/LogOutput.log` if you can.

The [full guide on GitHub](https://github.com/lmkHenlo/ReplayViewer/blob/v0.1.0/README.md) has every view, panel, option and setting, and how the mod works.

The icon is [Clapperboard](https://fontawesome.com/icons/clapperboard) from [Font Awesome Free](https://fontawesome.com) 7.3.1 by Fonticons, Inc., [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), recolored and put on a background.
