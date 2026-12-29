<p align="center">
  <img width="180" alt="HoryTweaks icon" src="Resources/Images/HoryTweaks-Icon.png" />
</p>

<h1 align="center">Welcome to HoryTweaks!</h1>
<br>

<p align="center">
  <a href="https://github.com/horizzon3507/HoryTweaks/releases">
    <img src="https://img.shields.io/github/downloads/horizzon3507/HoryTweaks/total?style=for-the-badge&color=red"/>
  </a>
  <a href="https://github.com/horizzon3507/HoryTweaks/releases/latest">
    <img src="https://img.shields.io/github/downloads/horizzon3507/HoryTweaks/latest/total?style=for-the-badge"/>
  </a>
</p>

# 💡 How To Install:
- <b>If you have BepInEx, download HT.dll in releases and move it into Among Us → BepinEx → Plugins</b>
- <b> If you don't have BepInEx:</b>
- Download the latest .zip file in the releases tab
- Extract the contents of the zip into your Among Us folder
- Paste the copied files directly into your Among Us game folder
- Shown below are the folder locations:
   - **Steam:** Right-click Among Us in your `Library` → `Manage` → `Browse local files`
   - **Epic Launcher:** Right-click Among Us in your Library → `Manage` → Click the folder icon in the Installation box
   - **Itch.io:** Open the Itch.io app → Right-click Among Us in your Library → `Manage` → `Open folder in Explorer`
   - **Xbox App:** Open the Xbox app → Right-click Among Us in your library → `Manage` → `Files` → `Browse...`
   - **Microsoft Store:** Check [this support article](https://answers.microsoft.com/en-us/xbox/forum/all/where-can-i-find-the-gamefiles-of-a-game/5cb9a0c3-7948-4316-abc5-f27d1767b932) on how to find and access your Among Us folder.
 - Your game folder should look similar to this after installation:
<img src="https://github.com/astra1dev/AUnlocker/assets/90265231/14226f03-a003-4efc-b27b-6df53fb394d6" width=410 height=240>****
‎ 

# ✅ Compatibility

| HoryTweaks | Among Us | BepInEx | Status |
| --- | --- | --- | --- |
| 2.4.0 | v19.1 (2026.12.1) | 6.0.0-be.785 | ✅ Tested in game on Steam |
| 2.4.0 | v19.0 (2026.9.29) | 6.0.0-be.785 | 🟡 Built for this version, not tested in game |
| 2.4.0 | v18.0 (2026.8.18) or older | - | ❌ Does not work |

The main menu shows your game version in the bottom left corner. A game update can break the mod until a new release is listed here.

| Platform | Status |
| --- | --- |
| Steam | ✅ Tested with Proton on Linux. Windows uses the same files |
| Epic Games, Microsoft Store, Xbox App on PC | 🟡 Same files as Steam, not tested |
| itch.io | 🟡 Not tested. This version of the game is 32-bit, so the .zip does not work. Install the x86 build of [BepInEx](https://builds.bepinex.dev/projects/bepinex_be) and add HT.dll |
| Android | 🟡 Builds from source with `dotnet build -c Android`, not tested and not in the releases |
| iOS and consoles | ❌ Not supported |

# 🎮 Features (v2.4.0):

## <b>♠️ Client Side settings:</b>
- Toggle Game Master (Spectator)
- Toggle Show FPS
- Instant Start: the match begins as soon as the host presses Start (off by default)
- Scroll To Zoom in the lobby or when dead (on by default)
- Chat Dark Mode for bubbles, quick chat, and the typing field
- Better Colorblind Text colored after each player color
- Unlock Everything for cosmetics, cosmicubes, and bundles locally (does not add them to your account)
- Long & Symbol Names: up to 20 characters with symbols, typed in the game's own name menu or with `/name` (off by default)
- Favorite color: `Shift`+click a color to request it in every lobby
- Six outfit presets in the color tab
- Toggle Lobby Music
- Toggle Info When Dead
- Command Helper with Tab autocomplete
- Toggle Chat Modifications
- Toggle Lobby Info
## <b>⚙️ Technical settings:</b>
- AFK detection samples player positions once per second of active play. Meetings, missed samples and changes to AFK settings restart the timer. Movement between samples can go undetected.
- Kick/Ban players under/above a certain level
- Kick/Ban invalid (Empty) Friendcodes
- Kick/Ban players who say "start"
- Banlist system
- Denyword and Denyname system
- Advanced Moderator system
- To add Admins/Moderators/VIP's, type the user's Friendcode in the designated files located in HT-DATA
- Enable No Game End
- Custom starting countdown
## <b>♻️ Automation settings:</b>
- Full Autohost and Rehost support
- Automatically rejoin lobby
- Automatically send winner info
- Automatically Send Map Votes
- Enable (configurable) Welcome Messages from Templates.txt
## <b>🔧 Gameplay Settings:</b>
- Change sabotage cooldown and durations
- Dead impostors can sabotage
- Disable critical sabotages (individual)
- Disable door sabotages
- Disable meeting calls first 30s
- Disable devices (per map, individual)
- Override decontamination time (per map)
- Disable spore triggers on The Fungle
- % Tasks completed for Crewmates to win
- Enable/Disable any task
- All players have same tasks
- Shield player who died first
- Hide and Seek: Custom Seeker count
## <b>🏆 Custom Gamemodes:</b>
- 0Kcd -> Set Kill Cooldown to 0.0
- Shift and Seek
- Poof and Seek
- Speedrun
## <b>👾 Custom Anticheat:</b>
- Detect invalid sabotages
- Detect malformed RPC's
- Detect invalid venting
- Detect invalid animations
- Detect invalid task completions
- Detect invalid kills
- Detect immortality cheats
- Block attempted votekicks
## <b>❓ Other Improvements:</b>
- Language support: English, Italian, Japanese, Russian, Simplified Chinese, Spanish
- Select a language in Language/YourLanguage.txt
- Preset system for mod settings
- Creatable and customizable Templates
- Eht Dleks (Reverse Skeld) Map
- Ability to cancel starting countdown
- Improved main menu
- Faster startup time
- Keeps running at full speed while unfocused
- Higher and more accurate Option ranges
- Always visible lobby timer
- Animations button in the top bar opens the game's animation test scene
- Faster chat cooldown (2.2s)
- 120 character chat limit, copy pasting
- <b>🎉 And this all works in public lobbies!</b>

### Chat and match reports

- With chat modifications enabled, HT grows the visible chat pool on demand up to 100 bubbles. The local text archive has no fixed message cap. It stays in RAM until you disconnect or change rooms. Use `/history 2` for the previous page. Up and Down recall typed messages and commands.
- After a match, use `/summary` in the lobby for roles, tasks, kills, ejections and disconnects. Use `/summary 2` for the next page. On PC, close chat and press F3 to cycle through the report. Both commands display results locally. The existing `/lastgame` command still shares the short result.

### Names, colors and outfits

- `Shift`+click a color in the customization menu to make it your favorite. A yellow check marks it. HT asks for it when you join a lobby. If someone else has it, HT asks again once it is free, unless you pick another color first. `Shift`+click it again to clear it.
- The selected outfit preset always follows what you wear. Pick another preset to switch your hat, skin, visor, pet and nameplate at once. Items you no longer own are skipped, not erased.
- `/name` changes your name in the current lobby and allows names someone else already uses. Other players can only use it if you allow it in Access Levels, and always with the game's own name rules.
- With Long & Symbol Names on, local games show the full name. Official servers expect at most 10 letters, numbers or spaces, so HT sends a shortened name when you connect to them. Custom servers get the full name, and many of them refuse it with "Your username is too long". Turn the setting off before joining those. `/name` sends exactly what you type, and a longer name can disconnect you from any online server.
- `/player` and `/history` results stay on your screen. Friend codes are never sent to the chat.

### Hotkeys
| HotKey              | Function                                    | Usable Scene                       |
| ------------------- | ------------------------------------------- | ---------------------------------- |
| `F3` | Cycle through the last match report | Lobby with chat closed |
| `Shift`+`L`+`Enter` | Force End Game                              | In Game                            |
| `Shift`+`M`+`Enter` | Skip meeting when active                    | In Game                            |
| `C`                 | Cancel game start                           | In Starting Countdown              |
| `Shift`             | Start the game immediately                  | In Starting Countdown              |
| `Shift`             | 5x Option increment                         | In Options Menu                    |
| `Shift`+click       | Set or clear your favorite color            | In Color Tab                       |
| Mouse wheel         | Zoom                                        | In Lobby or when dead              |
| `Tab`               | Complete a command, player, color or name   | In Chat                            |
| `Ctrl`              | Noclip in lobby                             | In Lobby                           |
| `Ctrl`              | 10x Option increment                        | In Options Menu                    |

### Chat Commands
| Command                                     | Function                                          |
| ------------------------------------------- | ------------------------------------------------- |
| /player {name}                              | Show a player's ID, color, level, platform, friend code and banlist hash locally. Also takes a friend code or an ID such as `ID3`. Without a name it lists everyone |
| /history [page] | Read the local room archive, newest page first |
| /summary [page] | Read the completed match report locally |
| /help [page] | Read five command descriptions per page. Use /help 2 for the next page. |
| /l<br>/lastgame                             | Send last game info                               |
| /r                                          | Send current gamemode/roles description           |
| /0kc<br>/sns<br>/sr<br>/pns                        | Send respective gamemode description              |
| /ban {name}                                 | Ban a player by name or ID                        |
| /kick {name}                                | Kick a player by name or ID                       |
| /cban {color}                               | Ban a player by color                             |
| /ckick {color}                              | Kick a player by color                            |
| /dump                                       | Copy the full local log, including chat and friend codes. Review it before sharing. |
| /eg<br>/endgame                             | Instantly end an ongoing game                     |
| /em<br>/endmeeting                          | Instantly end an ongoing meeting                  |
| /forceskip {true/false}                     | Force skip a meeting, optionally counting votes   |
| /ht<br>/socials                             | Send HT socials (GitHub)                          |
| /col<br>/color                              | Set color. Can be used to bypass color limit      | 
| /colorall {color}                           | Set everyone's color (host only)                  |
| /name {name}                                | Change your name in this lobby. Duplicates allowed |
| /reload                                     | Back up changed language files as .bak and reset to defaults         |
| /s<br>/start                                | Start game countdown                              |
| /vip<br>/moderator<br>/admin                | Add a user to respective list by name             |
| /t {template}                               | Send a Template from Templates.txt                |
| /seeker {name}                              | Queues a Seeker in HnS. First eligible names fill the configured slots            |
| /seekers                                    | Shows manual Seeker list in HnS                   |
| /clearseekers                               | Clears manual Seeker list in HnS                  |
| /mapvote                                    | Start a vote for the enabled maps      |
| /vote {letter} | Vote for an option in the current map or mode poll |
| /gmvote                                     | Starts a vote for the gamemode                    |
| /private                                    | Sets lobby to private                             |
| /public                                     | Sets lobby to public                              |
‎

### Local verification

Run `tools/verify.sh` from a full Git checkout with the .NET 10 SDK, Python 3.10+ and BepInEx interop assemblies. Set `BEPINEX_DIR` to the Steam BepInEx directory and `ANDROID_INTEROP` to the Android interop directory if they differ from the Linux defaults. Use `HT_OFFLINE=1` when all packages are cached.

The script builds both plugins without installing them. It checks presets, runs the logic tests and inspects compiled references, Harmony targets, embedded languages and removed features. Gameplay and rendering still require in-game tests.

### Performance checks

Run these commands after verification. The first three compare isolated routines against Git revision `e8320628` with tiered compilation disabled. The history benchmark compares formatting on receipt with formatting on demand for 100,000 messages in preallocated lists.

```sh
tools/benchmark-commands.sh
tools/benchmark-tasks.sh
tools/benchmark-chat.sh
DOTNET_TieredCompilation=0 dotnet run --project tests/HoryTweaks.Tests -c Release --no-build -- --benchmark-history
```

Report timer counts and filter sizes alongside results. A fresh filter rebuilds its in-memory index while the operating system can still cache file contents. These measurements exclude Unity and network traffic. Measure frame times separately in equivalent lobbies and matches.


HoryTweaks is a fork of [ApeMV's Among Us Revamped](https://github.com/ApeMV/AmongUsRevamped). The upstream project and its contributors retain credit for the original codebase. This rebranded fork was published on 2026-12-03; the git history records the modifications.

**Credit to these mods and their developers for their code:**
### :star: [AUnlocker](https://github.com/astra1dev/AUnlocker)
> - Original NumberOptionsPatch
> - Always Show Lobby Timer
> - Copy Pasting & Character Increase
> - Unlock Cosmetics patches
### :star: [EHR (Formerly TOHE+)](https://github.com/Gurge44/EndlessHostRoles)
> - Task Patching
### :star: [TOH](https://github.com/tukasa0001/TownOfHost) :
<!-- Historical option backup sources
// https://github.com/tukasa0001/TownOfHost/blob/main/Modules/OptionBackup/OptionBackupData.cs
// https://github.com/tukasa0001/TownOfHost/blob/main/Modules/OptionBackup/OptionBackupValue.cs
-->
> - OptionHolder & ClientOptionItem
### :star: [Super New Roles](https://github.com/ykundesu/SuperNewRoles) (SNR):
> - Credentials menu
### :star: [TOHY](https://github.com/Yumenopai/TownOfHost_Y) :
> - Zoom
### :star: [MoreGamemodes](https://github.com/Rabek009/MoreGamemodes)
> - Some Chat Patches
> - OptionItem System
### :star: [BetterAmongUs](https://github.com/D1GQ/BetterAmongUs)
> - Chat Dark Mode colors and theming behavior for bubbles, quick chat, and the typing field
> - `/player` command
> - Shift+click favorite color
> - Outfit presets
> - Custom mod stamp
> - Cheat client RPC signatures
>
> BetterAmongUs is made by [D1GQ](https://github.com/D1GQ) (head developer) with contributions from [Nyx](https://github.com/DeveloperNyx) and [At0mBomba](https://github.com/At0mBomba), and is also licensed under GPL-3.0.
---
This project is licensed under the GNU General Public License version 3.0. For more details, please refer to the [LICENSE](https://github.com/horizzon3507/HoryTweaks/blob/main/LICENSE) file.
---

<b>This mod is not affiliated with Among Us or Innersloth LLC, and the content contained therein is not endorsed or otherwise sponsored by Innersloth LLC. Portions of the materials contained herein are property of Innersloth LLC. © Innersloth LLC.</b>
