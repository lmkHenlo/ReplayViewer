# Replay Viewer _(ReplayViewer)_

[![license](https://img.shields.io/badge/license-MIT--0-blue.svg?style=flat-square)](LICENSE)
[![standard-readme compliant](https://img.shields.io/badge/readme%20style-standard-brightgreen.svg?style=flat-square)](https://github.com/RichardLitt/standard-readme)

Records every Super Battle Golf match you play and plays it back offline, forward or in reverse.

A BepInEx 5 mod, version 0.1.0, made for game version 1.5.1-868. When an update of the game takes away something that the mod needs for recording or for opening replays, a message in the main menu says what doesn't work until the mod is updated, too.

It records every match you play to `BepInEx/Replays`, whether you host or join, unless you turn `RecordMatches` off. Only you need the mod, and nothing is sent to anyone. **Replays** in the main menu lists them (see [The list of replays](#the-list-of-replays)).

In a replay, players, balls, carts, tees, the flag, item boxes, hazards, traffic, ice and items move as they did, forward or in reverse, from 0.25x to 4x. Footprints, hits, explosions, smoke and fire play in both directions, and the texts over heads are there in the language you played in. You hear the match from where the camera is, at every speed and in reverse (see [Sound](#sound)).

You see it through your own camera, any other player's, a golfer's own eyes, or a camera that you fly (see [Views](#views)). Your own view has what was on your screen: crosshairs and lock-on marks, the swing meter, tints and flashes. When you follow another player, you see their swing meter and crosshair. Item slots, the wind and more can be turned on (see [What is on the screen](#what-is-on-the-screen)). Everyone's name is over their head.

Panels around the match have a timeline, the players and a list of what happened: hits, knockouts, falls, deflected balls, finishes, quick chat, and who joined or left (see [The panels](#the-panels)). C takes everything off the picture, for recording a video. Esc goes back to the list.

## Table of Contents

- [Security](#security)
- [Install](#install)
  - [Dependencies](#dependencies)
  - [Updating](#updating)
  - [Removing](#removing)
- [Usage](#usage)
  - [The list of replays](#the-list-of-replays)
  - [How many replays are kept](#how-many-replays-are-kept)
  - [Views](#views)
  - [The panels](#the-panels)
  - [The options](#the-options)
  - [The clean recording view](#the-clean-recording-view)
  - [What is on the screen](#what-is-on-the-screen)
  - [Sound](#sound)
  - [What replays don't show](#what-replays-dont-show)
  - [Mouse and keys](#mouse-and-keys)
  - [If something goes wrong](#if-something-goes-wrong)
- [How it works](#how-it-works)
  - [Recording](#recording)
  - [The replay file](#the-replay-file)
  - [Playing it back](#playing-it-back)
  - [Other players' views](#other-players-views)
  - [After an update of the game](#after-an-update-of-the-game)
- [Building](#building)
- [Credits](#credits)
- [Contributing](#contributing)
- [License](#license)

## Security

A replay holds the names and the small profile pictures of everyone in the match, so whoever you give one to gets those as well. It also holds who did what to whom, what everyone had in their item slots, and the quick chat messages you saw. What people type or say is never saved, and neither are account numbers.

A replay that somebody gave you is checked while it is read, so a file that was made to do harm can't freeze the game or fill its memory.

## Install

- **r2modman:** download `lmkHenlo-ReplayViewer-0.1.0.zip` from the [releases](https://github.com/lmkHenlo/ReplayViewer/releases). In your profile, open Settings, pick **Import local mod** and choose the zip.
- **By hand:** put `ReplayViewer.dll` from the zip into `BepInEx/plugins`:

```text
Super Battle Golf/
└── BepInEx/
    └── plugins/
        └── ReplayViewer.dll
```

You can change the viewer and its keys while you watch a replay ([the options](#the-options)). All settings are in `BepInEx/config/com.lmkhenlo.replayviewer.cfg` once the game has run with the mod.

### Dependencies

You need [BepInExPack 5.4.2305](https://thunderstore.io/c/super-battle-golf/p/BepInEx/BepInExPack/) for Super Battle Golf.

### Updating

Import the new zip in the same way, or put the new `ReplayViewer.dll` in the place of the old one. If you have a beta, import it all the same: r2modman calls those 0.1.0, too. Your replays stay, and so does every setting in your settings file. One from a beta still has 99 for `ReplaysToKeep`, where a new one has 50.

### Removing

Removing the mod leaves your replays in `BepInEx/Replays`. That folder is in your r2modman profile, so deleting the profile deletes them. Copy the ones you want to keep first.

## Usage

```text
1. Play a match. It is recorded by itself.
2. In the main menu, click Replays.
3. Double click a replay to watch it.
4. In the replay: F1 to F12 watch a player, F is first person, and a click on the match lets you fly.
   Ctrl+P pauses, R reverses, N hides the panels, B opens the options, and Esc goes back to the list.
```

The viewer needs a mouse and a keyboard. A controller works in the list of replays, but not in a replay. All keys are under [Mouse and keys](#mouse-and-keys).

### The list of replays

**Replays** is above Settings in the main menu. If another mod adds a button there too, all of them move closer together.

Pinned replays come first, then the newest. **All**, **Hosted** and **Joined** at the left pick which ones you see. A click selects a replay, and a double click watches it. When you leave a replay, the list is as you left it.

The squares at the bottom left change the colors. There are eight looks: Graphite, Cream, Charcoal, Light gray, Peach, Mint, Sky and Lava. The squares under **Replay list** are for the list, where Cream shows the main menu's scenery behind it. Those under **Viewer** are for the panels you see in a replay. The two can differ. `ReplayListColors` and `ViewerColors` in the settings do the same, and a change there shows at once.

| Button | What it does |
| --- | --- |
| Watch | Plays the replay |
| Pin, Unpin | Keeps it until you delete it, at the top of the list |
| Edit note | Lets you type a note of up to 280 letters in the row. Enter or a click elsewhere saves it, and Esc doesn't |
| Delete | Asks once, then deletes the file for good |
| Open folder | Opens `BepInEx/Replays` |
| Back | Closes the list, as Esc does |

A replay in duller colors can't be watched, and its row says why: the file is damaged or from a newer version of the mod, or your version of the game has none of its holes. A tag next to the name says that a replay isn't whole, or was made with another version of the game. With a controller you can go through the list, watch, pin, delete and change the colors, but typing a note takes a keyboard.

### How many replays are kept

The newest 50 are kept. When a match has been saved, the oldest replays over that number are deleted, along with any check reports about them. `ReplaysToKeep` sets the number, and 0 keeps all of them. Lowering it does nothing until the next match is saved.

- Only replays that were recorded on this computer count, and only those are deleted. Partial ones are among them.
- Pinned replays, and replays that somebody gave you, don't count and are never deleted. Neither are files that can't be read, or whose description is damaged.
- The mod knows its own replays by their names and start times in `BepInEx/Replays/recorded-here.txt`. If you rename a replay, it counts as somebody else's and stays. Without that file nothing is deleted.
- The log says which replays were deleted, and which couldn't be.
- If the settings file is there but the number in it can't be read, all replays are kept, and a message in the main menu says so.
- A new settings file has the usual number again. If you copy your replays into a new profile, set the number or pin what you want to keep before the next match.

A match with 24 players takes about 84 MB an hour, and one with fewer players takes less. 50 long matches of that size are about 3.5 GB.

### Views

A replay opens on what you saw. From there you can go to any other view while it plays, and the camera glides from one to the next. `GlideSeconds` sets how long that takes, and 0 cuts straight there. `LookSensitivity` sets how far the mouse turns the camera.

| View | What it shows |
| --- | --- |
| Your own | Your camera exactly as it was, with what was on your screen |
| Another player's | Their camera, rebuilt from how they moved and aimed, as the game never sends it. While they aim it looks where they looked. When they run it looks where they run, which is off when they run to the side. Standing still it is a guess. The scope of a railgun shows only in first person |
| First person | The match from a golfer's own eyes, yours or anyone's, with their arms, club and body. It isn't what they saw, as the game shows them from behind |
| Third person | The same player, with a camera that you turn around them |
| Ball | The same around their ball |
| Free camera | A camera that floats anywhere, even through walls. `FreeCameraSoftness` sets how much it floats, and 0 makes it follow the keys and the mouse exactly. `FreeCameraSpeed` is how fast it flies. `WidestFreeCamera` (100 degrees) is how far it zooms out, or your field of view in the game when that is wider. T keeps it on the player you watched last while you fly and zoom, and the mouse doesn't turn it then. Flying toward them stops 3 m away. T again, another view, 0 or a saved spot lets go. Their card is marked meanwhile |

In first person your eyes look where your camera did, but at most 60 degrees to the side of your body: when your camera was turned further around, they turn back toward straight ahead. While you looked through the scope of your railgun, you look through it again. For other players, left and right come from how they moved, as in their own view. Up and down is known only while they aim most items, and is level otherwise.

While other players aim a railgun you look through its scope, too. That's the game's own rule until they begin to charge it. After that they can let go of the scope and the game doesn't tell anyone, so the replay takes it that they keep looking through it until they shoot or give up. Before a shot the crosshair goes over to where the beam went.

With `FirstPersonBody` off, the arms, club and body don't show. `FirstPersonHeadMovement` sets how much of the small movements of the head the picture follows, from 0 (as it is at first) to 100%. It always goes along with a fall or a dive.

Hold H and turn the wheel to zoom, in all views but your own and a railgun's scope in first person. `ZoomStep` sets how far each notch goes, and `ZoomSmoothness` in about how many seconds the camera gets there (0 is at once).

### The panels

| Panel | What it does |
| --- | --- |
| Players, along the top (`ShowPlayerRow`) | Everyone's golfer in their outfit, or their profile picture if that can't be drawn, with their strokes, a flag for whoever has finished the hole, and a line in the color of their team. Click one to watch them. When there are more than fit, use the arrows or the wheel |
| Hole, at the top right (`ShowHoleSign`) | Its number, its name and its par |
| Countdown, in the middle under the players (`ShowCountdown`) | The seconds that are left for the hole once somebody has finished it, in red for the last ones, and those of the overtime. Replays from before 0.1.0 don't have it |
| Events, at the left | What happened in each hole of the replay: who hit whom, and with what. Click a hole to open or close it, and an event to go to 5 seconds before it, or 5 seconds after it in reverse. The view goes to the player who did it, in the kind of view you had, or to their own view from the free camera. If somebody else did it and isn't on the hole then, only the time changes. Under the event you clicked it says more, with buttons to watch it from the players in it. The two menus on top pick a player, and hits, knockouts, scores or quick chat. **Collapse all** and **Expand all** close or open every hole at once. The wheel scrolls the list. L or the arrow at its edge hides it until you close the replay, and a small tab at the edge of the screen brings it back. With `StartWithEventList` off, a replay opens without the list |
| Timeline, at the bottom | Click or drag it to go to another time. Its marks are the events: red for hits and knockouts, green flags for finishes, purple for the rest. The tall ones are those that the menus of the list pick, and the others are short and gray |
| Buttons under it | Skip 5 seconds back or ahead, or 20 (`LongSkipSeconds`, 10 to 60), reverse, play or pause, pick the speed (`FinerSpeeds` adds 1.25x and 1.75x), and go to the previous or next event. In the middle are the views: the player's own, first person, third person, their ball, or the free camera. At the right you open the options, mute the sound, start the clean recording view, hide the panels or go back to the list of replays |

Keep the mouse on a button to see what it does and which key does the same, or on a player to see a name that is cut short.

N hides them all. Names above players stay. `ShowTime` shows the time at the top right while they are hidden. `ShowPlayerRow` and `ShowHoleSign` turn off just that panel.

The mod's own messages are above the bar while the panels show. Everywhere else, in the game's menu and in a match too, they are at the bottom left, in the colors picked for the viewer. Until the game has loaded its fonts, they are in plain boxes.

### The options

B, or **Options** at the bottom right, opens a window with three tabs. The replay goes on meanwhile, and what you change shows or is heard at once and is saved. N and L still hide and show the panels and the list of events beside it. B, Esc or the cross closes it.

- **Viewer** has everything about the panels, what is shown over the match, the speeds, first person and the camera. The window also opens while the panels are hidden, so that you can see what shows then.
- **Sound** has the volumes (see [Sound](#sound)).
- **Controls** has the keys. Each action has two boxes, **Key** and **Alternative**, and both keys do the same. Click a box and press a key, with Ctrl, Shift or Alt if you like, or the middle or a side button of the mouse. Ctrl, Shift or Alt alone only works for actions that you hold. Esc or a click elsewhere leaves it as it was.
  - If something else has that key, the window says what. **Use it here** takes it from there, and the other action gets the key that was in your box, if there was one and it can have it.
  - With the mouse on a row, the x in a box clears that key, and **Default** puts the row back.
  - The keys for the players and the camera spots are one row each. Click it for a key for each of them.

The button at the top right puts everything in the open tab back to how it was at first.

### The clean recording view

C, or the button with the red dot, takes everything off the picture so that you can record it with a program like OBS. The mod doesn't record video itself.

- **Gone:** the panels, names, texts over heads, crosshairs, lock-on marks, the swing meter, item slots, the wind, the countdown, the bar toward the hole, distance markers, the line of a shot, the time, the mod's messages and the mouse pointer.
- **Still there:** the match, and in your own view or through your own eyes the camera flashes, explosion flashes, the smoke bomb's tint and the old television.
- The keys work as ever, but N, B and L do nothing, and the mouse turns the camera in third person, around the ball and in the free camera. It goes on when the next hole begins. The game's loading screen shows in between.
- C or Esc ends it and brings back what was there before. Messages that came up meanwhile show then. A second Esc goes back to the list.

What other programs or mods draw over the game stays.

### What is on the screen

| | Your view | Another player's | First person | Third person and ball | Free camera |
| --- | --- | --- | --- | --- | --- |
| Names over heads (`ShowNames`) | Everyone else's | Everyone's but theirs | Everyone's but the golfer's | Everyone's | Everyone's |
| Texts over heads (`ShowTexts`) | Yes | Yes | Yes, but the golfer's own are out of sight | Yes | Yes |
| Item slots, swing meter (`ShowItemSlots`, `ShowSwingMeter`) | As you saw them | Theirs | The golfer's | Those of the player you follow | No |
| Crosshair (`ShowCrosshairs`) | As you saw it | Theirs, for what they aim | The golfer's, for what they aim | No | No |
| Lock-on marks (`ShowCrosshairs`) | As you saw them | No | Only yours | Only yours | No |
| Tints, flashes and the old television (`ShowScreenEffects`) | As you saw them | No | Only yours | No | No |
| Countdown to the end of the hole (`ShowCountdown`) | Yes | Yes | Yes | Yes | Yes |
| Wind (`ShowWind`) | Yes | Yes | Yes | Yes | Yes |
| Bar toward the hole (`ShowProgressBar`) | Yes | Yes, with their strokes | Yes, with the golfer's strokes | Yes, with the strokes of the player you follow | Yes, without strokes |
| Distance markers (`ShowDistanceMarkers`) | Flag and ball | Flag and their ball | Flag and the golfer's ball | Flag and ball; from the ball only the flag | Flag |
| Line of a shot (`ShowShotPreview`) | As you saw it | No | Only yours | Only yours | No |

The item slots and the last four are off until you turn on their setting, and the others are on until you turn it off. The swing meter always has its own wind. Replays from before 0.1.0 miss most of the ground on your own swing meter when the game ran faster than 60 frames a second. There it is worked out, too. While the panels show, the item slots, the bar toward the hole and the wind are hidden, as the panels are in their place. The swing meter stands beside the list of events, and the countdown is in the middle under the players. Press N to hide the panels, and everything is where the game has it.

Names are in the colors of the teams in a team match. Far away they are smaller and fade, as in a match. They stay when you hide the panels with N. A name or a text over a head that would be behind a panel isn't shown.

While you were out of a hole and watched somebody, your screen was about them. Your own view shows it like that; in first and third person you have your own items then, and no meter.

In first person, what hangs on the golfer's own head or over it isn't shown, such as the stars of a knockout or a crown. Everybody else's is, and so are the shields, smoke and fire around the golfer.

### Sound

A replay plays the sounds of the match with the game's own sound files. The replay itself only says which sounds there were, where and when, so it holds no sound, and never what anyone said in voice chat.

- You hear everything from where the camera is. A few sounds were only for the player who recorded the replay, such as charging a swing or a shot that just misses. You hear those in their own view and through their own eyes, as well as how water, ice, camera flashes and an electromagnet shield muffled their hearing.
- At other speeds and in reverse the sounds keep their pitch. Wind, city noise and music always go on forward at normal speed, and stand still while the replay does.
- The volumes of a replay are its own. The game's volumes don't change it, and a replay never changes the game's.

| In the Sound tab | At first | What it's for |
| --- | --- | --- |
| Overall volume (`SoundVolume`) | 50% | All of it |
| Effects (`EffectsVolume`) | 100% | Swings, steps, items, carts and everything else of the match |
| Announcer (`AnnouncerVolume`) | 100% | The announcer's voice |
| Ambience (`AmbienceVolume`) | 100% | Wind, city noise and the like |
| Music (`PlayMusic`) | Off | The music of the match |
| Music volume (`MusicVolume`) | 100% | How loud the music is while it's on |

M, or the speaker beside the red dot, mutes a replay and brings its sound back. The volumes stay as they are. It counts for every replay until you press it again or close the game.

Replays from before sounds were saved are silent. They say so when you open them, and their speaker is gray.

### What replays don't show

Trails are only drawn while a replay runs forward. In reverse, when a frame has too many effects to play, the oldest are hidden: `EffectBudgetMs` is how many milliseconds of a frame they may take.

The game never sends some things about other players, so a replay can't have them:

- How far up or down they looked, except while they aimed most items. With a few, such as a storm or a wall, it isn't known.
- The angle they swing at, and what their swing meter says about the ground ahead and the flag. Both are worked out here: the way a ball flew tells the angle it was hit at, and the ground is that of the hole. They can be off while somebody still changes the angle, or when a swing misses the ball.
- What they locked on to, and the line of their shots.
- Whether a storm or a wall could go where they pointed: the crosshair always looks as if it could.
- Whether they let go of their railgun's scope while they charged it. In first person they look through it for as long as they aim.
- That their fireball charges, when an airhorn set it off: its crosshair stays as it is.

In a match, names also fade behind walls and over players who lie on the ground, opponents have a sign beside theirs, and opponents hidden in smoke have no name at all. In a replay names don't fade like that, there is no sign, and players hidden in smoke keep their name.

### Mouse and keys

While the panels show, the mouse is a pointer. Press N to hide them, and it turns the camera in third person, around the ball and in the free camera, as far as in a match. In the clean recording view it does, too. A click on the match lets go of the player: the free camera starts exactly where the view was. If the player leaves, so it does by itself. While they are only hidden, such as before they come back on the course, the camera waits.

| Key | What it does |
| --- | --- |
| Space | Between the player's view and third person. From first person it goes to third person |
| F | First person, or back to the view before it |
| V | Between the player and their ball |
| F1 to F12 | Watch a player; F1 is you |
| Z, X | The previous or next player, in the same kind of view |
| Left or right click on the match | Let go of the player and fly |
| W, A, S, D, Q, E | Fly ahead, left, back, right, down and up |
| Shift, Ctrl (hold) | Fly four times as fast, or a quarter as fast |
| T | In the free camera: keep it on the player you watched last, or let go |
| 0 | To the hole |
| Ctrl+1 to Ctrl+9, 1 to 9 | Save the place of the camera, and go back there, in any replay of that hole |
| H (hold) and the wheel | Zoom, in all views but your own and a railgun's scope in first person. H twice ends it |
| Ctrl+P | Pause or play |
| R | Forward or reverse |
| Wheel, or Up and Down | The speed, from 0.25x to 4x. Over a panel the wheel scrolls that instead |
| Left, Right | 5 seconds back or ahead, or 20 with Shift (`LongSkipSeconds`) |
| Comma, Period | The previous or next event, and the player who did it |
| M | Mute the sound, or bring it back |
| N | Hide or show the panels |
| L | Hide or show the list of events |
| C | Begin or end the clean recording view |
| B | Open or close the options |
| A side button of the mouse (hold) | Cut to the next view instead of gliding there |
| Esc | Back to the list of replays. It closes an open menu or the options first, and ends the clean recording view first |

Steam takes its screenshots with F12, so that key does both until you change one of them.

All keys can be changed in [the options](#the-options), and so can the side button. The clicks on the match and turning the wheel can't. Without a key for going back, Esc does it. Without a key for the panels, you can still click Hide, and then the key for going back shows them again first. The places you save are in `BepInEx/Replays/camera-spots.txt`, a line for each.

The middle button and the side buttons of the mouse can be set for everything that a key can, also with Ctrl, Shift or Alt. The viewer calls them Mouse 3, 4 and 5. Both side buttons cut to the next view at first. When you use one for something else with Ctrl, Shift or Alt, the window doesn't ask, so clear it under **Cut to the next view**, or it does both.

The viewer calls each key by what is printed on it, whatever language your keyboard has. The table above, and the names in the settings file, go by the places on a US keyboard: on a French one, `Z` is the key with the W on it. A key whose print has a long name, like the circumflex of a French keyboard, keeps the name that it has on a US one.

In the settings file a second key stands after a bar, and the buttons are `MiddleButton`, `BackButton` and `ForwardButton`: `PlayPause = LeftCtrl+P | BackButton`. The keys for the players and the spots are lists: `Players = F1 | Numpad1, F2, F3`. `CutButtons` can have more than two, separated by commas. Keys can also be written the way the viewer shows them: `Ctrl+R`, `1`, `Esc`, `Mouse 4`. Letters and marks count by their places on a US keyboard there, too, and one that a US keyboard doesn't have can't be written. A key that isn't understood is named on the screen when you open a replay, and the action has its usual key until you change it.

### If something goes wrong

Open an [issue](https://github.com/lmkHenlo/ReplayViewer/issues) and say what you did and what you saw. `BepInEx/LogOutput.log` helps most. With `Reports` on, the mod also writes reports about each match and replay to `BepInEx/Replays/reports`, with a sheet of the golfers' pictures from the players' cards. A replay file has everyone's names and pictures in it, so think before you post one.

## How it works

A replay isn't a video, and it isn't the match simulated again. The mod samples what the game shows, and later puts stand-ins where everything was. So it can show any moment directly, forward or in reverse, without working through what came before.

### Recording

Once a frame, after everything has moved, the recorder reads the state of the game on your computer. Harmony patches tell it when the game starts an effect or a sound, or shows an event. It sends nothing and changes nothing in the match, so it works whether you host or join.

| What | How often |
| --- | --- |
| Players, balls, carts and everything else that moves | 30 times a second while it moves, and also in the frames around a hit or bounce |
| Your camera, and what is on your screen | Up to 60 times a second |
| Animations | Which one plays and how far through it is, as it changes |
| Effects and sounds | Which one, where and when. No audio is saved |
| Hits, knockouts, finishes, scores, items and quick chat | When they happen |

Times are kept in steps of 0.1 ms. A value is only saved when it has changed, so what stands still takes hardly any room.

Every 2 seconds the samples go to a thread of their own, which packs and writes them, so the game never waits for the disk.

### The replay file

An `.sbgreplay` file starts with a description that is kept twice. Pinning a replay or editing its note writes over the older copy, so a good one is always there. After it come blocks, compressed with Deflate, each with a CRC-32 checksum.

In the blocks, samples are kept column by column, as differences from what was expected. The first block of a hole has how everything stood when it began, and without it that hole can't be shown. Each later block needs only that one and begins with what has changed since, so a damaged one normally costs only its own 2 seconds. After a crash the replay plays up to the last whole block. Blocks of a kind that the mod doesn't know are skipped.

Since anyone can send you a replay, every size and number in it is checked before it is used, and a hole may only take a limited amount of memory.

### Playing it back

1. **The hole:** the mod loads the game's own scene of the hole with no match running, and unpacks that hole's samples into memory.
2. **Players and objects:** they are copies of the game's own models with the networking taken off. Players are the wardrobe character in the recorded outfit.
3. **Movement:** the path between two samples is a smooth curve. It has a break at a hit, and a teleport is never smoothed over.
4. **Animations:** each one is set straight to the recorded point for the moment on screen, so a swing looks the same in both directions.
5. **Effects:** particle systems are brought to the age they had at that moment. In reverse they are built anew as they get younger, within a time budget for each frame (`EffectBudgetMs`).
6. **Sound:** a second, silent copy of the game's sound engine plays the sounds it needs into memory. From there the mod puts them together in overlapping slices of 20 ms, which keeps their pitch at any speed and in reverse.

### Other players' views

Your own view is your recorded camera. The game never sends anyone else's, so the mod works those out for the whole hole at once. While a player aims, their body turns to where their camera looks, so that direction is known. While they run, they mostly face where they look. In between it is a guess that moves smoothly from one to the other.

### After an update of the game

At startup the mod checks every private part of the game that it uses. If an update took one away, only the feature that needs it turns off. When that is something it records, or when replays can't be opened, the main menu says so. What a replay can't show for that reason is in the log, and mostly on the screen when you watch one.

## Building

- Windows: `pwsh ./build.ps1` (PowerShell 7). Pass `-GameDir` or `-BepInExCore` if yours are elsewhere.
- Linux or macOS with the .NET 8 SDK: `./build.sh`. `./dev.sh test` runs the tests and `./dev.sh check` confirms the game still has what the mod uses, as it was, and that the version is the same in all files. After an update of the game, look at what it names, and write down the new state with `./dev.sh check save`. Set `MANAGED` and `BEPINEX_CORE` to the game's `Managed` folder and BepInEx's `core` folder.

## Credits

The mod's icon uses the [Clapperboard](https://fontawesome.com/icons/clapperboard) icon from [Font Awesome Free](https://fontawesome.com) 7.3.1 by Fonticons, Inc., licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). It was recolored and put on a background.

## Contributing

Questions, ideas and reports of what doesn't work are welcome as [issues](https://github.com/lmkHenlo/ReplayViewer/issues). [If something goes wrong](#if-something-goes-wrong) says what helps in a report. Pull requests aren't accepted.

## License

[MIT-0](https://github.com/lmkHenlo/ReplayViewer/blob/v0.1.0/LICENSE) (MIT No Attribution) © 2026 lmkHenlo. The icon stays under the license named in [Credits](#credits).
