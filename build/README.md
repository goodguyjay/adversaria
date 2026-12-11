# Releases (Velopack)

`pwsh build/pack.ps1 -Version 1.0.1` publishes the app self-contained and packs it into
`artifacts/releases/<rid>/` (`win-x64` on Windows, `linux-x64` elsewhere; override with `-Rid`).
Reuse the same output folder across versions to get delta packages.

The pack id is `Adversaria.Desktop`, deliberately not `Adversaria`: Velopack installs into
`%LocalAppData%/<packId>` and uninstalling deletes that folder, while the app keeps its config and
snapshots in `%LocalAppData%/Adversaria`.

## Testing updates locally

1. Pack an old version into its own folder and install it:
   `pwsh build/pack.ps1 -Version 1.0.0 -OutputDir artifacts/install-test`, then run the
   `*-Setup.exe` (Windows) or the `.AppImage` (Linux) from that folder.
2. Pack a newer version into the feed folder: `pwsh build/pack.ps1 -Version 1.0.1`.
3. Point the installed app at the feed and use settings > updates > "check for updates":
   `ADVERSARIA_UPDATE_SOURCE=<repo>/artifacts/releases/<rid>` (environment), or set `updateSource`
   in `config.json` under the app data folder.

For GitHub later, set the source to the repository URL (`https://github.com/<owner>/<repo>`); the
service switches to Velopack's `GithubSource` automatically. Windows uninstall: Settings > Apps, or
`%LocalAppData%/Adversaria.Desktop/Update.exe uninstall`.
