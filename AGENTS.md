# Aetherial Eviction

## Build

- Requires Windows, .NET 10 SDK, and x64. Dalamud files come from the Dalamud .NET SDK.
- Windows .NET CLI: `C:\Program Files\dotnet\dotnet.exe`.
- Solution is at the repo root: `AetherialEviction.slnx`.
- Debug x64 output: `AetherialEviction/bin/x64/Debug/AetherialEviction.dll`.
- Build Debug x64 from PowerShell:
  - `& 'C:\Program Files\dotnet\dotnet.exe' build 'D:\Coding\C#\Aetherial Eviction\AetherialEviction\AetherialEviction.csproj' --configuration Debug -p:Platform=x64`
- From the repository root:
  - `dotnet restore AetherialEviction.slnx --locked-mode -p:Platform=x64`
  - `dotnet build AetherialEviction.slnx --configuration Release -p:Platform=x64 --no-restore`
- No test project, lint/format command, or code generator exists. CI is `.github/workflows/build.yml` and `release.yml`.
- Preserve `AetherialEviction/packages.lock.json`; do not edit `bin/`, `obj/`, `.vs/`, or user files.

## Architecture

- `AetherialEviction/Plugin.cs` is the Dalamud entrypoint and composition root.
- `BackgroundRenderGateService.cs` controls ECommons render suppression and combat/transition bypasses.
- `WindowPlacementService.cs` discovers, moves, and sizes the native FFXIV window across monitors.
- `CharacterFolderService.cs` writes `_Name@HomeWorld` marker files into character config folders.
- `AutoLoginService.cs` reconnects to the last character after disconnects and optionally at startup.
- `Configuration.cs` stores persisted Dalamud configuration; `ConfigWindow.cs` owns configuration UI.

The plugin targets `net10.0-windows`, uses unsafe code, and calls `psapi.dll` and `user32.dll`. Changes to native handles, render gating, working-set trimming, or lobby automation require live FFXIV/Dalamud validation; a successful build is not runtime verification.

## Release

- Releases are published through the central repo `baanderson40/dalamud_plugins`; see its `STANDARDS.md`.
- `<Version>` in `AetherialEviction/AetherialEviction.csproj` is the only version source. Four parts: `major.minor.patch.build`.
- To release: bump `<Version>` in a commit on the default branch, push, then from the central repo run
  `scripts/release.sh <this-repo-dir> <version>`. It pushes tag `v<version>`.
- `.github/workflows/release.yml` builds, checks `latest.zip`, publishes the GitHub release, and notifies
  the central repo, which regenerates `repo.json`.
- Do not create tags, releases, or edit `repo.json` by hand.
- Manifest metadata lives in `AetherialEviction/AetherialEviction.json`; DalamudPackager adds AssemblyVersion and DalamudApiLevel.
