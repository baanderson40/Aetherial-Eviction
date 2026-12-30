# Aetherial Eviction

<img src="images/icon.png" alt="Aetherial Eviction icon" width="96" align="right">

Reduce resource pressure across multiple FFXIV clients.

## Features

- **Memory trimming:** trims the client's working set when it passes a threshold, skipping combat, loading and the active window.
- **Background render gate:** stops rendering while the client is inactive or minimized, with combat and duty-completion bypasses.
- **Window position:** saves and restores the game window's position and size across monitors.
- **Character folders:** adds an empty `_Name@HomeWorld` file to each character's config folder so folders are identifiable outside the game.
- **AutoLogin (off by default):** reconnects to the last character after a disconnect, retrying lobby server errors with backoff. Optional login at game startup.

## Installation

1. In game, open `/xlsettings` → **Experimental**.
2. Under **Custom Plugin Repositories**, add:
   `https://raw.githubusercontent.com/baanderson40/dalamud_plugins/main/repo.json`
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

Report issues on [GitHub Issues](https://github.com/baanderson40/Aetherial-Eviction/issues).

## License

AGPL-3.0-or-later. See [LICENSE.md](LICENSE.md).
