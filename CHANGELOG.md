# Changelog

We follow Hory versioning (**Simple `MAJOR.MINOR`**) and [Keep a Changelog](https://keepachangelog.com/). HoryTweaks is a single **Mod** surface.

<details>
<summary>To see more about versioning, expand this.</summary>

Versions and tags use three numbers with **no `v` prefix**, a format inherited from Among Us Revamped (e.g. `2.3.0`, `2.4.0`).

- **Major**: a rewrite or a breaking change to saved settings.
- **Minor**: an announced release with features, improvements and rolled-up fixes.
- **Silent patches / hotfixes**: bump the third digit only (`2.4.1`) without a changelog entry. The next minor release rolls them up.

Here the installable surface is the **Mod**, the BepInEx plugin you drop into the game's `BepInEx/plugins` folder.

| Part | What you install | Example |
| --- | --- | --- |
| **Mod** | `HT.dll` BepInEx plugin | `2.4.0` |

With one surface there is no `m` in the tag and no per-surface sections, just the version notes.

</details>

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
