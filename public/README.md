<div align="center">
  <img src="https://raw.githubusercontent.com/neelrajdev/Plyfinch/main/assets/plyfinch.png" width="315" alt="Plyfinch">
  <h3>Open a project in one keystroke. Pick up where you left off.</h3>
  <p>A Windows workspace manager for apps, folders and browser tabs.</p>
  <a href="https://github.com/neelrajdev/Plyfinch/releases/latest/download/Plyfinch-Setup.exe"><img alt="Download Windows installer" src="https://img.shields.io/badge/Download_Setup-.EXE-795BE6?style=for-the-badge"></a>
  <a href="https://github.com/neelrajdev/Plyfinch/releases/latest/download/Plyfinch-win-x64.zip"><img alt="Download portable ZIP" src="https://img.shields.io/badge/Portable-.ZIP-147C80?style=for-the-badge"></a>
  <p><a href="https://github.com/neelrajdev/Plyfinch/releases/latest">Release notes</a> · <a href="https://github.com/neelrajdev/Plyfinch/releases/latest/download/SHA256SUMS.txt">SHA-256 checksums</a> · <a href="https://github.com/neelrajdev/Plyfinch/issues">Report a problem</a></p>
</div>

![Development workspace with separate Portfolio and Client website projects](https://raw.githubusercontent.com/neelrajdev/Plyfinch/main/assets/projects.png)

## Choose your download

Windows 10 22H2 or Windows 11, x64.

| Download | Best for | Getting started |
| --- | --- | --- |
| [Standalone installer](https://github.com/neelrajdev/Plyfinch/releases/latest/download/Plyfinch-Setup.exe) | Most people | Choose an installation folder and open Plyfinch from Start. The .NET desktop runtime is included. |
| [Portable ZIP](https://github.com/neelrajdev/Plyfinch/releases/latest/download/Plyfinch-win-x64.zip) | Running without installing | Install the [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0), extract the entire ZIP, then run **Plyfinch.exe**. Keep all files together. |

The current Windows builds are unsigned. Windows may show an unknown publisher warning. Check the file with `Get-FileHash .\Plyfinch-Setup.exe -Algorithm SHA256` in PowerShell and compare with the linked checksums. GitHub’s **Source code** archives contain this public documentation. Use the two downloads above for the app.

## Set up your first project

1. Choose **Discover my apps** to suggest workspaces from local Start menu shortcuts, registered apps and common install paths. An optional PowerShell check verifies app locations. You can decline elevation or choose **Skip scan** and add apps yourself.
2. Open **Development → New project**, name it **Portfolio** and add VS Code. Choose **Open with folder** and select your project directory. Add Spotify as a second app.
3. Choose **Launch**. VS Code opens your project and Spotify starts alongside it. Launching **Development** separately leaves the projects inside it closed.
4. In project details, choose **Set shortcut**. Try **Ctrl + Alt + Shift + P**. Choose **Settings → Start with Windows → Tray** for shortcuts at sign-in without opening the dashboard. Startup is optional. Gaming and recovery pause shortcuts.

## Save a moment or reuse a setup

| When you want to… | Use |
| --- | --- |
| Start the same tools each day | **Workspaces** and **Projects** store the items to launch. |
| Remember what is open right now | **Running apps → Save snapshot** adds a dated copy to **History**. Everything stays open. |
| Leave work for a game | Save documents first. Select the items to close, start gaming and review any prompts. The dashboard can unload to the tray. |
| Bring your work back | **History → Restore** reopens a snapshot. Open its details to choose individual items. |
| Connect browser tabs | Follow the [Chrome, Edge and Firefox guide](https://github.com/neelrajdev/Plyfinch/blob/main/browser-connections.md). Test with a few ordinary tabs first. |

Plyfinch cannot recover unsaved edits, form contents or private browsing sessions. Some apps keep background processes running after their windows close. Review the results before relying on a restore.

<details>
<summary>See the dashboard and setup</summary>

![Plyfinch home in the Iris theme](https://raw.githubusercontent.com/neelrajdev/Plyfinch/main/assets/home.png)
![Plyfinch setup on Windows](https://raw.githubusercontent.com/neelrajdev/Plyfinch/main/assets/setup.png)

</details>

## Updates and privacy

Open **Settings → Software updates → Check for updates** to review the latest stable release. Downloads are checked against GitHub’s SHA-256 digest. Installed copies offer setup after confirmation. Portable copies show the verified ZIP in Explorer. Exit Plyfinch before replacing files. To upgrade from an earlier version without this button, use the downloads above.

Automatic checks are optional and run daily while the dashboard is active. They contact GitHub for release information. The tray does no update polling. Your saved workspaces and snapshots stay in an encrypted library under `%LOCALAPPDATA%\Checkpoint` for your Windows account. The tray stores assigned key combinations separately. Removing the app leaves your library in place.

For help, [open an issue](https://github.com/neelrajdev/Plyfinch/issues/new) with the app version, Windows version and steps to reproduce. Remove personal folder paths and browser URLs first. Never attach your library.
