# Aetherial Eviction

<img src="images/icon.png" alt="Aetherial Eviction icon" width="96" align="right">

Reduce resource pressure across multiple FFXIV clients.

[![Latest version](https://img.shields.io/github/v/release/baanderson40/Aetherial-Eviction?style=for-the-badge&label=Latest%20version&color=E0455F)](https://github.com/baanderson40/Aetherial-Eviction/releases/latest)
[![Total downloads](https://img.shields.io/github/downloads/baanderson40/Aetherial-Eviction/total?style=for-the-badge&label=Total%20downloads&color=E0455F)](https://github.com/baanderson40/Aetherial-Eviction/releases)
[![Last release](https://img.shields.io/github/release-date/baanderson40/Aetherial-Eviction?style=for-the-badge&label=Last%20release&color=E0455F)](https://github.com/baanderson40/Aetherial-Eviction/releases/latest)

## Features

- **Memory trimming:** trims the client's working set when it passes a threshold, skipping combat, loading and the active window.
- **Background render gate:** stops rendering while the client is inactive or minimized, with combat and duty-completion bypasses.
- **Window position:** saves and restores the game window's position and size across monitors.
- **Character folders:** adds an empty `_Name@HomeWorld` file to each character's config folder so folders are identifiable outside the game.
- **AutoLogin (off by default):** reconnects to the last character after a disconnect, retrying lobby server errors with backoff. Optional login at game startup.

## Installation

1. In game, open `/xlsettings` → **Experimental**.
2. Under **Custom Plugin Repositories**, add:

   ```
   https://raw.githubusercontent.com/baanderson40/dalamud_plugins/main/repo.json
   ```

3. Save, then install **Aetherial Eviction** from `/xlplugins`.

## Requirements

None.

## Usage

| Command | Description |
|---|---|
| `/ae` or `/aeviction` | Open the settings window. |
| `/ae memory enable\|disable\|toggle` | Toggle memory trimming. |
| `/ae background enable\|disable\|toggle` | Toggle background no-render. |
| `/ae window enable\|disable\|toggle\|load\|save\|reset` | Manage window placement. |
| `/ae status` | Print current feature status. |
| `/ae help` | List commands. |

## Configuration

Each feature has its own tab in the settings window. AutoLogin saves the last character you logged in with, so log in once with it enabled before relying on it. Disable other reconnect automation while AutoLogin is on.

## Building from source

See the [build guide](https://github.com/baanderson40/dalamud_plugins/blob/main/BUILDING.md).

```powershell
dotnet build .\AetherialEviction\AetherialEviction.csproj -c Release -p:Platform=x64
```

## Support

This plugin is independent and is not affiliated with any Discord server, including [Puni.sh](https://discord.com/channels/1001823907193552978/1001831016773730314), [Combat Reborn](https://discord.com/channels/1064448004498653245/1246635621506617375), and [XIVLauncher & Dalamud](https://discord.com/channels/581875019861328007/585958820061249537).

Please don’t ask questions about this plugin or request support on Discord. Report issues and ask for support on [GitHub Issues](https://github.com/baanderson40/Aetherial-Eviction/issues) instead.

## License

AGPL-3.0-or-later. See [LICENSE.md](LICENSE.md).
