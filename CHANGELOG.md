# Changelog

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the versions follow [Semantic Versioning](https://semver.org/).

## [0.1.0] - not released yet

The first release. What is new since beta 2, whose replays still open:

### Added

- The viewer has panels in place of the plain buttons: every player's golfer and strokes along the top, the hole with its name and par, a list of events for every hole of the replay, and a bar with all buttons, the time and a timeline that you can click and drag, with a mark for each event. The list can be filtered by player and kind, its holes open and close one by one or all at once, and a click on an event goes there, switches to the player who did it and offers to watch it from each player in it. What the mouse is on says what it does, and which key does the same.
- A first person view: F (`FirstPerson`) or its button shows the match from a golfer's own eyes, for every player and also in replays you already have. With `FirstPersonBody` off, their arms, club and body don't show, and `FirstPersonHeadMovement` lets the picture follow the small movements of their head, which it doesn't at first. How far up or down other players looked is known only while they aimed most items. While they aim a railgun you look through its scope, as they most likely did.
- Sound. Replays save which sounds a match had, where and when, and play them with the game's own sound files, at every speed and in reverse, at their usual pitch. You hear them from where the camera is. Voice chat is never saved. Replays you already have stay silent, and say so.
- A Sound tab in the options with volumes for replays alone: `SoundVolume` for all of it, `EffectsVolume`, `AnnouncerVolume` and `AmbienceVolume`, and the music of the match, which is off at first (`PlayMusic`, `MusicVolume`).
- M (`Mute`) or the speaker in the bar mutes replays and brings their sound back.
- L (`EventList`) or the arrow at the edge of the list of events hides it, until you close the replay.
- The panels come in the same eight looks as the list of replays, with a choice of their own: the squares under Viewer at the bottom left of the list, those in the options window, or `ViewerColors`.
- Four more looks for the list of replays and the viewer: Peach, Mint, Sky and Lava.
- Names above players, in the colors of the teams in a team match. They stay when the panels are hidden, aren't drawn behind them, and `ShowNames` turns them off.
- A clean recording view: C (`CleanView`) or the button with the red dot takes everything off the picture but the match, for recording a video. C or Esc brings it all back.
- A window for the options: B (`Options`) or its button in the bar opens it while the replay goes on. One tab has all settings of the viewer, with switches and sliders that show what they do at once. Another has the keys: click a box and press a key. If something else has that key, it says what, and can take it from there. N and L still hide and show the panels and the list of events while the window is open.
- T (`FacePlayer`) keeps the free camera on the player you watched last. It turns with them while you fly and zoom, until you press it again or go to another view.
- Each action can have a second key that does the same. In the settings file it stands after a bar: `Space | Tab`.
- More settings for the viewer. A change counts at once, also in a replay that is open:
  - `ShowPlayerRow` and `ShowHoleSign` for the panels, and `StartWithEventList` for whether a replay opens with the list of events.
  - `ShowTexts`, `ShowCrosshairs`, `ShowSwingMeter` and `ShowScreenEffects` for what is over the match.
  - `ShowItemSlots` for the item slots and `ShowTime` for the time at the top right, both while the panels are hidden and off by default.
  - `LongSkipSeconds` for how far the long skip goes, 10 to 60 seconds, and `FinerSpeeds` for 1.25x and 1.75x.
  - `ZoomStep` and `ZoomSmoothness` for the zoom, and `WidestFreeCamera` for how far the free camera zooms out.
- The middle and side buttons of the mouse can be set for everything that a key can (`MiddleButton`, `BackButton`, `ForwardButton`), and `CutButtons` takes keys as well.
- The check reports name the settings that you have changed.
- The countdown to the end of a hole, which begins once somebody has finished it, is recorded and shown, overtime included. `ShowCountdown` turns it off. Replays you already have don't have it.
- The swing meter of other players has the ground ahead and the flag, in every replay. The game doesn't send those, so they are worked out.

### Changed

- A new icon: a clapperboard in celadon on dark gray, from Font Awesome Free.
- The license is MIT No Attribution (MIT-0) from this version on. The betas stay under MIT.
- The newest 50 replays are kept by default, not 99. A settings file that you already have keeps its number in `ReplaysToKeep`.
- The item slots of a replay are off by default. `ShowItemSlots` turns them on.
- While the panels show, the item slots, the bar toward the hole and the wind (`ShowWind`) are hidden, the swing meter stands beside the list of events, and the countdown is in the middle under the players.
- The mod's messages have the look and the colors of the viewer, in the menu and in a match too, and show above the bar while the panels are there.
- Comma and period (`PreviousEvent`, `NextEvent`) also switch to the player who did what comes, as a click in the list of events does.

### Fixed

- The ground ahead on your own swing meter is saved when the game runs faster than 60 frames a second. Before, most of it was missing. Older replays show it, too: there it is worked out.
- The power on other players' swing meters rises evenly, and ends at what their swing was worth. It jittered, as it comes over the network unevenly. This helps older replays, too.
- An Esc that closes a message of the game's no longer closes the replay as well.
- When another player comes back on the course, their view points the right way at once.
- When something of a match can't be recorded because of an error, a message says so, the replay's row in the list says what it is without, and the next match tries it again. Before, it stayed off until you restarted the game, and only the log said so.
- When an update of the game takes away something that the mod uses, only what needs it stops, and a message in the main menu or in the replay says what that is. Before, some changes could have stopped the game itself, or the recording of every golfer.
- A hole that is too long for the memory, in a very large lobby, opens with its end missing and says so. Before, it didn't open.
- A replay file that was made to do harm can't freeze the game or fill its memory.
- Keys are called by what is printed on your keyboard, also when it isn't a US one. The settings file also takes `Ctrl+R`, `1`, `Esc` or `Mouse 4`, as the viewer shows them, and a key that isn't understood is named on the screen.
- When another part of the game fails just before recording, that frame is recorded all the same. Before, a replay could have a gap that nothing mentioned.
- The replay list says all of why a replay is partial, on more lines when it is long. Before, the end was cut off.
- The letters of "Delete", when the mod asks whether to delete a replay, are white. They were gray, which was hard to read.
- A replay that a full or a slow disk cut short says so in the list. Before, it said that the game closed.
- Joining a match in the middle costs a shorter frame as you arrive.
- When the settings file doesn't say how many replays to keep, or not in a way that can be read, all are kept and a message in the main menu says so. Before, the usual number counted, and older replays were deleted.
- When the folder with the replays can't be read for a moment, the list keeps what it shows. Before, it said that there were no replays.
- When the settings file can't be written, the mod works with the settings it has, and a message in the main menu says so. Before, it didn't start.

## [0.1.0-beta.2] - 2026-12-26

### Changed

- A new icon: a video camera, from Font Awesome Free.
- The wind at the top left of a replay is off by default. `ShowWind` turns it on, also while a replay is open.

## [0.1.0-beta.1] - 2026-12-26

The first beta.

### Added

- Settings for recording, the viewer and its keys.
- Every match you play is saved in `BepInEx/Replays`: players, balls, carts, items, hazards, effects, scores, outfits and your own view.
- When a match has been saved, the oldest replays over the number in `ReplaysToKeep` (99, or 0 for all) are deleted. Pinned replays, ones that somebody gave you, renamed ones and ones that can't be read are never deleted and don't count.
- A Replays button in the main menu opens a list of your replays, with the course, holes, players, date, length and result of each. You can watch them, pin them, give them a note, delete them and open their folder. When you leave a replay, the list is there again as you left it.
- The list comes in four looks: Graphite, Cream, Charcoal and Light gray. The squares at its bottom left change them, and so does `ReplayListColors`.
- Saved matches play back offline, forward or in reverse, through your own view: players in their outfits, balls, carts and their riders, tees, the flag, item boxes, hazards, traffic, ice and the items people hold or throw.
- Effects play back in both directions: footprints, hits, splashes, explosions and their scorch marks, smoke, fire, storm clouds, and the particles on carts, items and players. Trails are drawn while a replay runs forward.
- Effects look as they did for everyone: in their team's colors, with swings as strong as they were, stars over players who are knocked out, railgun shots in full length, and fire, lightning, shields and the steps of giants at the right size.
- The effects that players wear for holing out are recorded and play back at the hole.
- In every other view the display follows the player you watch: their item slots, their swing meter and, in their own view, the crosshair of what they aim. Everyone's item slots are saved for that.
- Your own view has what was on your screen: the marks on what you locked on to, the crosshair of the item you aimed with the railgun's scope, the smoke bomb's tint, camera flashes with their sparkles and the flashes of explosions, the swing meter with the flag and the ground ahead, your item slots, the swing's angle, and the wind. Explosions only flash if the game's own setting for that is on.
- What happens in a hole is saved: who hit, knocked out or eliminated whom and with what, falls, deflected balls, finishes, domination and revenge, the quick chat you saw, and who joined or left. Comma and period (`PreviousEvent`, `NextEvent`) go from one event to another, 5 seconds before you see it whichever way the replay runs, and a line says what is coming. Chat that people type is never saved.
- The texts that pop up over heads, such as points and penalties, show again in every view, in the language they were in.
- A replay holds the small profile picture of each player, as the game shows it on that bar. Whoever you give a replay to gets the pictures with it, like the names. No account numbers are saved.
- Three extras, off by default: the bar toward the hole with everyone's picture (`ShowProgressBar`) and the markers over the flag and the ball with their distance (`ShowDistanceMarkers`), both in every view, and the line of your own shots (`ShowShotPreview`).
- Views: your own, any other player's (rebuilt from how they moved and aimed), third person, the ball, and a free camera that floats through walls (`FreeCameraSoftness`). The camera glides from one to the next (`GlideSeconds`, or hold a `CutButtons` button to cut). A click on the match lets go of the player, and N hides the buttons so that the mouse turns the camera.
- Keys for all of it: players, views, flying, zoom, speed, skipping, pausing and reversing. Up to nine places for the camera can be saved for each hole, in `BepInEx/Replays/camera-spots.txt`.
- Under water, lava and fog the picture looks as it does in a match, in every view.

[0.1.0]: https://github.com/lmkHenlo/ReplayViewer/releases/tag/v0.1.0
[0.1.0-beta.2]: https://github.com/lmkHenlo/ReplayViewer/releases/tag/v0.1.0-beta.2
[0.1.0-beta.1]: https://github.com/lmkHenlo/ReplayViewer/releases/tag/v0.1.0-beta.1
