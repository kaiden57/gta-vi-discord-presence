# GTA VI Discord Rich Presence

Shows this on your Discord profile while GTA VI is running through a PC launcher:

> **Playing Grand Theft Auto VI**<br>
> In Ocean Beach, Vice Beach<br>
> Vodka Launcher<br>
> 1:12:40 elapsed

It has two parts:

- `GtaViPresence.exe`, a tray app that spots the launcher and talks to Discord on your PC.
- `mod/discord-presence`, a small Lua mod that gives the app your in-game position. Without it, everything but the location still works.

It contains no game files, and does not download, launch or change the game.

## Setup

You need Windows and GTA VI already running through a PC launcher.

### 1. Download

Click **Code > Download ZIP** on this page and extract it anywhere.

### 2. Make your Discord application

1. Go to <https://discord.com/developers/applications> and click **New Application**.
2. Name it `Grand Theft Auto VI`. That name is what shows after "Playing".
3. Copy its **Application ID**.

### 3. Add your ID

1. Rename `config.example.ini` to `config.ini`.
2. Open it and paste your ID after `client_id=`, then save.

### 4. Run it

Start `GtaViPresence.exe`. It sits in the system tray; hover over it to see its status. Start the game and your profile
shows the game, the launcher and the time played.

In Discord, **Settings > Activity Privacy** has to allow sharing your activity.

### 5. Show your location (optional)

1. Close the game.
2. Download [ViceHook](https://github.com/0x000NULL/vicehook/releases/latest) (0.16.0 or newer), the `windows-x64` zip.
3. Copy `ViceHook.dll` and `ViceLua.asi` from its `bin` folder into your launcher's mods folder. If you already use ViceHook with
   ViceMenu, skip this. For Vodka the folder is `%LOCALAPPDATA%\VODKA\mods`.
4. Copy the `mod\discord-presence` folder into `scripts` in that mods folder. Make `scripts` if it isn't there. For Vodka you end up with
   `%LOCALAPPDATA%\VODKA\mods\scripts\discord-presence\main.lua`.
5. Start the game and load your save. The location shows within about 20 seconds.

## Settings

`config.ini` is read again whenever you save it.

| Setting | What it does |
|---|---|
| `client_id` | Your Discord Application ID |
| `show_location` | `false` hides where you are |
| `show_launcher` | `false` hides the launcher name |
| `large_image` | Optional. The name of an image from your Discord app's Rich Presence > Art Assets page |
| `mods_folder` | Optional. Your launcher's mods folder, if the app doesn't find it |

## Launchers

`launchers.txt` lists the launchers it knows. To add one, add a line; the first match wins:

```
exe name without .exe | text its folder path must contain (blank for any) | name to show on Discord
```

Vodka is tested. LARP, Darner, VIctory and the others are listed but untested, and some exe names may need fixing.

## Good to know

- The location is the closest named area, because the map data has centre points and not borders. Near an edge it can name the neighbour.
- Mods stop while the pause menu is open, so the app shows "(paused)" after 20 seconds without a new position. A long loading screen looks the same.
- Discord limits updates, so a change can take about 15 seconds to show.
- This is an unofficial fan project, not affiliated with Rockstar Games, Take-Two or Discord.

## Building

Run `build.cmd`. It uses the C# compiler that comes with Windows.

## Credits

Area names and positions in `src/places.txt` come from [ViceHook](https://github.com/0x000NULL/vicehook):

MIT License, Copyright (c) 2026 Ethan Aldrich

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
