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

Close Among Us, open a terminal and paste one line. It finds the game, brings BepInEx and installs the mod. Run it again to update.

**Windows, PowerShell**
```powershell
curl.exe -fsSL https://github.com/horizzon3507/HoryTweaks/releases/latest/download/install.ps1 | Out-String | iex
```

**Windows, Command Prompt**
```bat
curl -fsSL https://github.com/horizzon3507/HoryTweaks/releases/latest/download/install.cmd -o "%TEMP%\ht.cmd" && "%TEMP%\ht.cmd"
```

**Linux**
```bash
curl -fsSL https://github.com/horizzon3507/HoryTweaks/releases/latest/download/install.sh | bash
```

| Option | PowerShell, before the line | Command Prompt, at the end | Linux, at the end |
| --- | --- | --- | --- |
| Choose the game folder | `$env:HT_DIR = "C:\path\Among Us"` | `-Dir "C:\path\Among Us"` | `-s -- --dir "/path/Among Us"` |
| Remove the mod | `$env:HT_UNINSTALL = 1` | `-Uninstall` | `-s -- --uninstall` |

The first start needs internet and can take a few minutes on a black screen. Files the installer replaces go to a `HoryTweaks-backup` folder next to the game.

### By hand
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
| 2.5.0 | v19.1 (2026.12.1) | 6.0.0-be.785 | 🟡 Tested in local games on Steam. Not tested on official online servers |
| 2.5.0 | v19.0 (2026.9.29) | 6.0.0-be.735 | Compiled against Steam and Android GameLibs |
| 2.4.1 | v19.1 (2026.12.1) | 6.0.0-be.785 | ✅ Tested in game on Steam |
| 2.4.1 | v19.0 (2026.9.29) | 6.0.0-be.785 | 🟡 Built for this version, not tested in game |
| 2.4.1 | v18.0 (2026.8.18) or older | - | ❌ Does not work |

The main menu shows your game version in the bottom left corner. A game update can break the mod until a new release is listed here.

| Platform | Status |
| --- | --- |
| Steam | 2.5.0 tested locally with Proton on Linux. Windows uses the same files |
| Epic Games, Microsoft Store, Xbox App on PC | 🟡 Same files as Steam, not tested |
| itch.io, or any 32-bit copy of the game | 🟡 Not tested. The installer picks the right package. By hand, use the `-x86.zip` if your game is 32-bit |
| Android | 🟡 Builds from source with `dotnet build -c Android`, not tested and not in the releases |
| iOS and consoles | ❌ Not supported |

# 🎮 Features (v2.5.0):

## <b>♠️ Client Side settings:</b>
- Toggle Game Master (Spectator)
- Toggle Show FPS
- Instant Start: the match begins as soon as the host presses Start (off by default)
- Scroll To Zoom in the lobby or when dead (on by default)
- Chat Dark Mode for bubbles, quick chat, and the typing field
- Better Colorblind Text colored after each player color
- Unlock Everything for cosmetics, cosmicubes, and bundles locally (does not add them to your account)
- The end screen lists every player with role icon, tasks or kills, and who died or left
- Favorite color: `Shift`+click or hold a color, and HT takes it in every lobby as soon as it is free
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
- **Evil Tweaks** appears only while hosting. Its bottom-left ON/OFF switch is saved. The individual choices reset each lobby. Turning the switch off clears them immediately; a role or tasks already dealt cannot be taken back.
  - In the lobby, **Ctrl+click** chooses an option for the next match. A plain click only undoes it. Then press **Start** or start as usual.
  - **Vent Mode**: as crew, use the vent button or `V` without replacing your role. You can still exit if you turn it off in a vent. Impostors and Engineers retain their native abilities.
  - **Lightning Kill**: impostors have no kill cooldown in Classic games. Can be switched during a match.
  - **100 Tasks**: 85 common, long and short tasks for everyone. The game cannot hold more than 255 per player. A Judge needs half of them before delivering a verdict.
  - **Paint Everyone**: choose a color in the lobby with two or more players. It applies once, after the intro. The separate `/colorall` command is unchanged.
  - **Force Skip**: skip the current meeting. Only shown during a match.
  - **Choose Class**: `Ctrl`+click to pick the role you start the next match with. It takes a place in the draw, so the number of impostors does not change. Guardian Angel and Spirit Guide start as Crewmate and change on death.
  - **Kill Mode**: `Ctrl`+click to enable an extra kill button or `Q` for a living crew host. No personal cooldown. Distance, walls and protection still apply. It grants no team information or vent access and has no effect on impostors.
    - **Normal** leaves a body.
    - **Viper** has to be chosen before the match. A guest's game only draws the dissolving body for a Viper, so crewmate guests' games are told you are one. Nothing is shown to them, and on a crew role you never appear as an impostor: while you are alive, ejections that match do not say whether anyone was an impostor, and your real team is restored before the end screen. Impostor guests keep seeing your real role and a normal body. Phantom and Noisemaker keep normal bodies, because their abilities would stop working for others.
    - **Cleaner** removes the body in solo practice with bots. With peers it leaves a normal body so everyone can report it. It never moves either player outside the map.
  - **Fake Visual**: as impostor, use the real consoles of the visual tasks with the Use button, whether or not the match has them: clean any vent, submit a medbay scan, prime shields and empty the garbage or chute. Completing them counts for nothing. Others see the animations when **Visual Tasks** is on. The Fungle has no vent cleaning, scanner or shields, and Polus has no shields.
  - Choose Class, Kill Mode and Fake Visual work in Classic games, in public and private rooms. If your role cancels a choice, a notice says so when the match starts. Tested in local games, including a guest without the mod, but not on official online servers, where the server may still reject a kill made with a crew role.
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
- Check incoming chat, names, task IDs, meetings, vent IDs, scanner flags and ability requests before they reach the game. Ignore duplicate task completions.
- Block invalid sabotage and repair updates on supported maps. Check kill requests and role-specific abilities. In local games the host also rejects incoming host-only results.
- Detect Invalid RPCs limits free chat to five messages per two-second window per connection. Malformed messages are discarded even with alerts off.
- Hacking Punishment still defaults to Ban for matched custom payloads. Short signatures shared by other mods only trigger a warning. Gameplay checks block invalid requests and use local warnings instead of automatic penalties.
- Review Role Claims After Games is on by default. During normal meetings, the host checks explicit statements such as `Ana é cientista`, `Bob: Engineer` and `Lu is Phantom`. The first claim about each uniquely named living player counts. Self-claims and known impostor teammates are excluded.
- Only the host's postgame `/summary` flags a living speaker who correctly identified at least three distinct special roles without a recognized miss. This can happen through ordinary deduction. No penalty applies. A silent role overlay on another device cannot be detected from the host.
- Spectator labels require confirmed local death and clear on revival. The intro no longer logs the role roster.
- Block attempted votekicks
## <b>❓ Other Improvements:</b>
- Language support: English, Italian, Japanese, Russian, Simplified Chinese, Spanish
- Select a language in Language/YourLanguage.txt
- Preset system for mod settings
- Creatable and customizable Templates
- Eht Dleks (Reverse Skeld) Map
- Ability to cancel starting countdown
- The game's tablet main menu, shaded with your color, with GitHub, Latest and Animations buttons
- Faster startup time
- Keeps running at full speed while unfocused
- Higher and more accurate Option ranges
- Always visible lobby timer
- **Animations** opens the game's test scene. Use **Studio** in the sidebar of Player, Kill, Eject, Meeting or Pets. Each switch replaces only that page. Turn it off to return, or use **Return to Game** to leave directly.
- Player and Pets export a single pose or 1–5 seconds of the selected animation. Kill has two editable names, normal and classic looks, and all three animation groups. Eject keeps the native vote controls. Meeting only has a color and a classic style, because its card draws nothing else.
- Exports go to `HT-DATA/Animations`. Click the format to cycle. **Sound** selects lossless AVI with stereo PCM. APNG and AVI use 60 fps, PNG can be a sequence, sheet or still, and GIF uses 50 fps to preserve timing in centiseconds. Capture advances the game in fixed steps, so exporting may take longer than playback. Cutscenes use screen resolution; individual views use a square at screen height.
- **Essential Badge** hides the mod badge in the animation scene, during meeting calls and during ejections, then restores it.
- This version's changelog in the game's News screen, in the language of the game or of the mod
- Faster chat cooldown (2.2s)
- 120 character chat limit, copy pasting
- <b>🎉 And this all works in public lobbies!</b>

### Chat and match reports

- With chat modifications enabled, HT grows the visible chat pool on demand up to 100 bubbles. The local text archive has no fixed message cap. It stays in RAM until you disconnect or change rooms. Use `/history 2` for the previous page. Up and Down recall typed messages and commands.
- After a match, use `/summary` in the lobby for roles, tasks, kills, ejections and disconnects. Use `/summary 2` for the next page. On PC, close chat and press F3 to cycle through the report. Both commands display results locally. The existing `/lastgame` command still shares the short result.

### Names, colors and outfits

- `Shift`+click a color in the customization menu, or hold it for half a second, to make it your favorite. A yellow check marks it. HT takes it when you mark it and when you join a lobby. If someone else has it, HT takes it once that player leaves or changes color. You can still pick another color by hand. `Shift`+click or hold it again to clear it.
- The selected outfit preset always follows what you wear. Pick another preset to switch your hat, skin, visor, pet and nameplate at once. Items you wear stay on, even after the game reloads your inventory and even without Unlock Everything.
- As host, `/name` changes your name in the lobby and allows duplicates. Your own name lasts for every match until you leave the room, and never changes the saved name. It follows the game's own name rules: up to 10 letters, numbers or spaces. Other players can only use it if you allow it in Access Levels.
- As a guest, if the host runs HT and grants you access, type `/cmd name Alex` to request a public change. HT rooms are declared as normal, so the request may be visible in chat.
- Guest `/help` and Tab show the commands available on your client.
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
| `Shift`+click or hold | Set or clear your favorite color            | In Color Tab                       |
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
| /col<br>/color<br>/colour                   | Set your color (0–17).                            |
| /colorall {color}                           | Set everyone's color (host only)                  |
| /name {name}                                | Set your lobby name.                           |
| /cmd name {name}                            | Ask an HT host to change your public lobby name. Requires permission. |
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

### Release files

`tools/package.sh` builds the mod and writes the packages, the installers and their checksums to `bin/release-<version>`. It pins the BepInEx downloads by SHA-256. Upload everything in that folder to the release whose tag is the version.

### Local verification

Run `tools/verify.sh` from a full Git checkout with the .NET 10 SDK, Python 3.10+ and BepInEx interop assemblies. Set `BEPINEX_DIR` to the Steam BepInEx directory and `ANDROID_INTEROP` to the Android interop directory if they differ from the Linux defaults. Use `HT_OFFLINE=1` when all packages are cached.

The script builds both plugins without installing them. It checks presets, runs the logic tests and inspects compiled references, Harmony targets, embedded languages and removed features. Gameplay and rendering still require in-game tests.

For the Linux Steam test, close Among Us and run `bash tools/test-steam.sh` after verification. It needs Proton Experimental, a working Steam prefix, BepInEx, Bubblewrap, Cage, Xwayland, grim and iproute2. The script starts two headless clients on an isolated loopback network. The host loads the local Release build. Both clients use disposable saves and a test plugin. The installed plugins stay unchanged.

The test checks `/name` on the host and exercises the host's RPC handler with local Hazel readers. It enables No Game End for the two-player match and simulates spectator status for one frame on the host to verify label cleanup. Reports in `bin/steam-tests/` can contain player names and screenshots. Keep them private.

Run `bash tools/test-steam.sh --guest` with HT on both clients to check guest utilities. The test inspects the protocol version offline and never connects to a public server. Use `--roles` for the Tweaks switches, paint timing, crew abilities and impostor cooldown with eight dummies. Use `--studio` for the five Studio pages, exports and direct return to the menu.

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
### :star: [Among Us Revamped](https://github.com/ApeMV/AmongUsRevamped) (AUR)
> - HoryTweaks is a fork of this mod, and most of its features come from it
>
> Among Us Revamped is made by [ApeMV](https://github.com/ApeMV), and is also licensed under GPL-3.0.
### :star: [AUnlocker](https://github.com/AstralKitsune/AUnlocker)
> - Original NumberOptionsPatch
> - Always Show Lobby Timer
> - Copy Pasting & Character Increase
> - Unlock Cosmetics patches
>
> AUnlocker is made by [AstralKitsune](https://github.com/AstralKitsune) with contributions from [ApeMV](https://github.com/ApeMV), [Mungles337](https://github.com/Mungles337) and [XtraCube](https://github.com/XtraCube), and is also licensed under GPL-3.0.
### :star: [EHR (Formerly TOHE+)](https://github.com/Gurge44/EndlessHostRoles)
> - Task Patching
>
> Endless Host Roles is made by [Gurge44](https://github.com/Gurge44) (head developer) with contributions from [HyperAtill](https://github.com/HyperAtill), [PEPPERcula](https://github.com/PEPPERcula), [Tommy-XL](https://github.com/Tommy-XL), [ZypherusKhan](https://github.com/ZypherusKhan), [PHGaming121](https://github.com/PHGaming121) and others, and is also licensed under GPL-3.0.
### :star: [TOH](https://github.com/tukasa0001/TownOfHost) :
<!-- Historical option backup sources
// https://github.com/tukasa0001/TownOfHost/blob/main/Modules/OptionBackup/OptionBackupData.cs
// https://github.com/tukasa0001/TownOfHost/blob/main/Modules/OptionBackup/OptionBackupValue.cs
-->
> - OptionHolder & ClientOptionItem
>
> Town Of Host is made by [EmptyBottle](https://github.com/tukasa0001) with contributions from [Tanakarina](https://github.com/tanakanira0118), [しゅー](https://github.com/shu-TownofHost), [kihi](https://github.com/Kihi1120), [TAKU_GG](https://github.com/TAKUGG), [そうくん](https://github.com/soukunsandesu), [みぃー](https://github.com/mii-47), [たんぽぽ](https://github.com/tampopo-dandelion), [こう。](https://github.com/kou-hetare), [ゆりの](https://github.com/yurinakira), [Masami](https://github.com/Masami4711), [じゅき](https://github.com/jukimaguro1) and [はいず](https://github.com/Hyz-sui), and is also licensed under GPL-3.0.
### :star: [Super New Roles](https://github.com/SuperNewRoles/SuperNewRoles) (SNR):
> - Credentials menu
>
> Super New Roles is made by [ykundesu](https://github.com/ykundesu) with contributions from [Kurato-Tsukishiro](https://github.com/Kurato-Tsukishiro), [Sakurander](https://github.com/Sakurander), [satsumaimoamo](https://github.com/satsumaimoamo), [seono968](https://github.com/seono968), [UKON256](https://github.com/UKON256), [Gurei-471](https://github.com/Gurei-471) and others, and is also licensed under GPL-3.0.
### :star: [TOHY](https://github.com/Yumenopai/TownOfHost_Y) :
> - Zoom
>
> Town Of Host_Y is made by [Yumenopai](https://github.com/Yumenopai) with contributions from [くろにゃんこ](https://github.com/schwKatz), [希氷](https://github.com/Kihi1120) and [たばすこ](https://github.com/Tabasco1410), is a fork of Town Of Host, and is also licensed under GPL-3.0.
### :star: [MoreGamemodes](https://github.com/Rabek009/MoreGamemodes)
> - Some Chat Patches
> - OptionItem System
>
> MoreGamemodes is made by [Rabek009](https://github.com/Rabek009) with contributions from [CallOfCreator](https://github.com/CallOfCreator), [AmongUsafk](https://github.com/AmongUsafk) and [LezaiYa1](https://github.com/LezaiYa1), and is also licensed under GPL-3.0.
### :star: [BetterAmongUs](https://github.com/D1GQ/BetterAmongUs)
> - Chat Dark Mode colors and theming behavior for bubbles, quick chat, and the typing field
> - `/player` command
> - Favorite color
> - Outfit presets
> - Custom mod stamp
> - Mod changelog in the News screen
> - Cheat client RPC signatures
> - Player list on the end screen
>
> BetterAmongUs is made by [D1GQ](https://github.com/D1GQ) (head developer) with contributions from [Nyx](https://github.com/DeveloperNyx) and [At0mBomba](https://github.com/At0mBomba), and is also licensed under GPL-3.0.
### :star: [Hydra](https://github.com/MrDiamond64/Hydra)
> - Grouped color packets and host kill rules in Evil Tweaks
>
> Hydra is made by [MrDiamond64](https://github.com/MrDiamond64), and is also licensed under GPL-3.0.
---
This project is licensed under the GNU General Public License version 3.0. For more details, please refer to the [LICENSE](https://github.com/horizzon3507/HoryTweaks/blob/main/LICENSE) file.
---

<b>This mod is not affiliated with Among Us or Innersloth LLC, and the content contained therein is not endorsed or otherwise sponsored by Innersloth LLC. Portions of the materials contained herein are property of Innersloth LLC. © Innersloth LLC.</b>
