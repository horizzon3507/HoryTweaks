# Changelog

We follow Hory versioning (**Simple `MAJOR.MINOR`**) and [Keep a Changelog](https://keepachangelog.com/). HoryTweaks is a single **Mod** surface.

<details>
<summary>To see more about versioning, expand this.</summary>

Versions and tags use three numbers with **no `v` prefix**, a format inherited from Among Us Revamped (e.g. `2.3.0`, `2.4.0`).

- **Major**: a rewrite or a breaking change to saved settings.
- **Minor**: an announced release with features, improvements and rolled-up fixes.
- **Patches / hotfixes**: bump the third digit only (`2.4.1`). Every version has an entry here and in the game's News screen (`Resources/Changelog`).

Here the installable surface is the **Mod**, the BepInEx plugin you drop into the game's `BepInEx/plugins` folder.

| Part | What you install | Example |
| --- | --- | --- |
| **Mod** | `HT.dll` BepInEx plugin | `2.5.0` |

With one surface there is no `m` in the tag and no per-surface sections, just the version notes.

</details>

## 2.5.0 · 01/01/2027

Evil Tweaks with its own page, five animation Studios, a player list on the end screen, stronger host checks and one-line installers. This version was made for the Mod as a stable release on 01/01/2027 (2.5.0).

- One-line installers for PowerShell, Command Prompt and the Linux terminal. They find the game in Steam, Epic, itch.io, the Xbox app or Heroic, bring BepInEx when it is missing or outdated, check the download and keep your settings and other mods. On Linux they also set Wine to load the mod, so no launch option is needed.
- The host checks RPC lengths, UTF-8, packed IDs, ability requests, tasks, vents, reports and sabotage updates. Invalid actions are blocked before processing. Ambiguous evidence only prompts local review. The existing penalty setting still applies to full custom RPC signatures.
- Chat flood protection limits each connection to five messages per two-second window. Moderator commands check the connection and friend code.
- Review Role Claims After Games adds a private note to the host's `/summary` for repeated correct special-role claims by living players. It never triggers a kick or ban. It cannot detect silent client-side overlays.
- Spectator labels wait for confirmed death and clear on revival. Removed the role roster from the intro log.
- `/name` keeps the lobby alias across profile refreshes, delayed name writes and roster updates without changing the saved profile.
- **Tweaks** groups display, chat and lobby controls. **Evil Tweaks** has its own ON/OFF switch, with Start at the bottom center.
  - In the lobby, **Ctrl+click** chooses settings for the next match. A plain click only undoes a choice.
  - **Vent Mode** adds vents without replacing a crew role. Impostors keep their own vent and kill controls. **Lightning Kill** remains a separate match-wide setting.
  - **100 Tasks** deals 85 common, long and short tasks each, one player at a time. A player cannot hold more than 255.
  - **Paint Everyone** takes effect after the intro, not in the lobby.
  - **Force Skip** appears during a match and **Start** in the lobby.
  - **Choose Class** (`Ctrl`+click) shows every role of the game with its icon. The host starts with the picked one and the number of impostors stays the same. Guardian Angel and Spirit Guide start as Crewmate and change on death.
  - **Kill Mode** adds a crew-only button without a personal cooldown. **Cleaner** no longer teleports players. It removes the body only in solo practice.
  - **Fake Visual** (`Ctrl`+click) lets an impostor host clean any vent, scan in medbay, prime shields and empty the garbage, even when the match has no such task. Others see it with Visual Tasks on.
  - A crew host using Viper bodies never shows as an impostor: ejections stay unconfirmed while it lives, and the end screen gets the real team.
  - Choose Class, Kill Mode and Fake Visual work in Classic games, in public and private rooms. A notice says when your role cancels a choice.
  - Kill Mode no longer loses clicks, spends Guardian Angel shields like a normal kill, and skips players on ladders and platforms. Paint Everyone sends its colors in grouped packets.
- **Animations** has five sidebar Studios, independent character names, classic animations, direct return and 60 fps APNG or lossless AVI export with optional stereo sound. GIF and PNG exports remain available.
- **Essential Badge** hides the badge during meeting calls, ejections and in the animation scene.
- The end screen lists every player with role icon, tasks or kills, and who died or left.
- Items you wear stay equipped when the game reloads the account inventory, even if the account does not own them.
- The lobby's dog picture is now a "@horyhours no TikTok!" sign.
- A host's `/name` now lasts for every match in the same room.
- The main menu shows the game's own tablet again, shaded with your color.
- Lobby music follows playback and setting changes. Removed the shared per-frame lobby hook and full reader copies from packet checks.
- Guest help and completion cover local commands. Guests can ask an HT host for a public rename with `/cmd name`.

## 2.4.1 · 29/12/2026

A small patch: the changelog inside the game, a favorite color that keeps its promise, and no more refused names. This version was made for the Mod as a stable release on 29/12/2026 (2.4.1).

- The game's News screen shows the changes of the version you are running, even offline. It comes in all 16 game languages and follows the mod's language if you set one.
- Removed Long & Symbol Names. Names follow the game's own rules everywhere, so custom servers no longer refuse them with "Your username is too long". `/name` now takes up to 10 letters, numbers or spaces.
- HT takes your favorite color whenever it is free: when you mark it, when you join a lobby, and when the player wearing it leaves or changes color. It no longer gives up after you pick another color.
- Hold a color for half a second to mark it, as an alternative to `Shift`+click. The yellow check sits where the game puts its own.
- The Animations button no longer overlaps the Friends button, at any window size.
- Fixed an error the main menu's top bar repeated on every frame.
- The README lists Among Us Revamped as the mod this one is a fork of, and names the authors and license of every credited mod.

## 2.4.0 · 28/12/2026

Names, colors and outfits, a readable dark chat field, and a rework of the mod's busiest code. This version was made for the Mod as a stable release on 28/12/2026 (2.4.0).

- `/player` shows a player's ID, color, level, platform, friend code and banlist hash in your local chat only. Without a name it lists everyone. Works for guests too.
- `/colorall {color}` sets everyone's color. Host only.
- `/name {name}` changes your name in the lobby and allows duplicates. A new Access Levels option decides who else can use it, and only the host can by default.
- Long & Symbol Names (off by default) accepts up to 20 characters with symbols in the game's name menu and in `/name`. Official servers receive a shortened name when you connect.
- Player, color, template and name commands complete with `Tab`. `/kick`, `/ban` and the other name commands also take an ID such as `ID3`, for lobbies with repeated names.
- `Shift`+click a color to request it in every lobby, as soon as it is free.
- Six outfit presets in the color tab.
- Instant Start (off by default) skips the countdown when the host presses Start.
- Scroll To Zoom (on by default) can now be turned off.
- `/history` and `/summary` keep the room's chat and the last match report on your side. Up and Down recall what you typed.
- Better Colorblind Text and Unlock Everything as client settings.
- The mod stamp uses the HoryTweaks icon, and the animation tester moved to an Animations button in the top bar.
- Fixed white text on a white chat field after the pointer passed over it in dark mode.
- Fixed local lobbies kicking every guest for not having a friend code.
- The malformed RPC detection was never connected and now runs. It follows your Hacking Punishment setting, which bans by default.
- Names and notifications can no longer inject rich text, and unreadable chat packets are dropped.
- Lobby labels, options, chat, AFK checks and task counters reuse cached state instead of rebuilding it every frame.
- Various other bug fixes
