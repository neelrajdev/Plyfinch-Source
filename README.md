<p align="center">
  <img src="https://raw.githubusercontent.com/neelrajdev/Plyfinch-Source/main/brand/plyfinch.png" width="108" alt="Plyfinch logo">
</p>

<h1 align="center"><a href="https://github.com/neelrajdev/Plyfinch-Source">Plyfinch</a></h1>

<p align="center">
  <strong>Your apps, folders and browser tabs, ready for the task at hand.</strong><br>
  Open a project with one shortcut. Save your desktop before a game. Pick up where you left off.<br>
  Free and open source for Windows. No account or cloud sync required.
</p>

<p align="center">
  <a href="https://github.com/neelrajdev/Plyfinch/releases/latest/download/Plyfinch-Setup.exe"><img src="https://raw.githubusercontent.com/neelrajdev/Plyfinch/main/assets/installer.png" width="246" alt="Download standalone Windows installer"></a>
  &nbsp;
  <a href="https://github.com/neelrajdev/Plyfinch/releases/latest/download/Plyfinch-win-x64.zip"><img src="https://raw.githubusercontent.com/neelrajdev/Plyfinch/main/assets/portable.png" width="246" alt="Download portable ZIP for Windows"></a>
  <br>
  <sub>Windows 10 22H2 and Windows 11 · x64 · <a href="https://github.com/neelrajdev/Plyfinch/releases">All releases</a> · <a href="https://github.com/neelrajdev/Plyfinch/releases/latest/download/SHA256SUMS.txt">SHA-256 checksums</a></sub>
</p>

<p align="center">
  <a href="https://github.com/neelrajdev/Plyfinch/releases/latest"><img alt="Latest stable release" src="https://img.shields.io/github/v/release/neelrajdev/Plyfinch?label=release&amp;color=815bd6"></a>
  <a href="https://github.com/neelrajdev/Plyfinch-Source/actions/workflows/windows.yml"><img alt="Windows build and test status" src="https://github.com/neelrajdev/Plyfinch-Source/actions/workflows/windows.yml/badge.svg?branch=main"></a>
  <a href="https://github.com/neelrajdev/Plyfinch-Source/blob/main/LICENSE"><img src="https://img.shields.io/badge/license-MIT-287a73" alt="MIT license"></a>
</p>

<p align="center">
  <a href="#download">Download</a> · <a href="#your-first-project">Quick start</a> · <a href="https://github.com/neelrajdev/Plyfinch-Source/blob/main/docs/guide.md">User guide</a> · <a href="https://github.com/neelrajdev/Plyfinch-Source">Source code</a> · <a href="#how-it-works">Architecture</a> · <a href="https://github.com/neelrajdev/Plyfinch-Source/blob/main/CONTRIBUTING.md">Contribute</a>
</p>

## What is Plyfinch?

You’re halfway through a project. Your editor is open to the right folder, your browser has three groups of research tabs, and a few apps are still sitting in the tray. You want to play a game without rebuilding that setup tomorrow.

Plyfinch saves the items you choose, asks those apps to close and lets you restore the whole desktop or just the parts you need. For routines you repeat every day, create a workspace and give it a shortcut.

<table>
<tr>
<td width="33%" valign="top"><strong>🗂️ Workspaces</strong><br><br>Keep a reusable set of apps and folders for work, study or gaming.</td>
<td width="33%" valign="top"><strong>⌨️ Projects</strong><br><br>Give each project its own files, launch button and global keyboard shortcut.</td>
<td width="33%" valign="top"><strong>🕘 Snapshots</strong><br><br>Save a moment in time. Restore a full session or choose individual items.</td>
</tr>
</table>

<p align="center">
  <img src="https://raw.githubusercontent.com/neelrajdev/Plyfinch/main/assets/home.png" width="820" alt="Plyfinch Home in the Iris theme with a floating navigation dock, workspaces and recent snapshots">
</p>

## Download

| Windows x64 | Best for | How to start |
| --- | --- | --- |
| [**Standalone installer**](https://github.com/neelrajdev/Plyfinch/releases/latest/download/Plyfinch-Setup.exe) | Most people | Choose a folder and open Plyfinch from Start. The desktop runtime is included. |
| [**Portable ZIP**](https://github.com/neelrajdev/Plyfinch/releases/latest/download/Plyfinch-win-x64.zip) | Running without an installer | Install the [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0), extract the entire ZIP and run `Plyfinch.exe`. |

> **Windows builds are unsigned.** Windows may display an unknown publisher warning. Use the links above for the app. GitHub’s automatically generated source archives do not contain the built app.

<details>
<summary>Preview setup and check a download</summary>

![Plyfinch setup showing installation progress](https://raw.githubusercontent.com/neelrajdev/Plyfinch/main/assets/setup.png)

Run the matching PowerShell command in your downloads folder. Compare the result with the [published checksums](https://github.com/neelrajdev/Plyfinch/releases/latest/download/SHA256SUMS.txt) for the same release.

```powershell
Get-FileHash .\Plyfinch-Setup.exe -Algorithm SHA256
Get-FileHash .\Plyfinch-win-x64.zip -Algorithm SHA256
```

</details>

## Your first project

Imagine **Development** holds two projects. **Portfolio** needs VS Code and Spotify. **Client website** uses a different folder and a terminal. Each project can start independently.

![Two projects in the Development workspace, with Start coding assigned to Portfolio](https://raw.githubusercontent.com/neelrajdev/Plyfinch/main/assets/projects.png)

1. Choose **Discover my apps** to get suggested workspaces, or **Skip scan** and create **Development** manually.
2. Open **Development → New project**, name it **Portfolio** and choose VS Code.
3. Select **Open with folder**, pick your project directory and add Spotify as a second app.
4. Open project details and choose **Set shortcut**. Try <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Shift</kbd> + <kbd>P</kbd>. Save it, then press the keys to open both apps.

**Want that shortcut at sign-in?** Choose **Settings → Start with Windows → Tray**. The native helper listens for assigned shortcuts without keeping the dashboard open. Gaming and recovery pause those shortcuts.

## Save, switch and restore

| When you want to… | Choose | What happens |
| --- | --- | --- |
| Save your current desktop | **Running apps → Save snapshot** | Checked items are saved to History. Your apps stay open. |
| Change tasks | **Switch workspace** | Preview which apps can stay open, which can close and what will launch. |
| Make room for a game | **Start gaming** | Plyfinch saves a recovery snapshot before asking the selected apps to close. **Check again** looks for remaining background processes. |
| Bring back one tab group | **History → Choose items** | Select the group and use **Restore selected**. Other items stay saved. |
| Back up at the end of the day | **Automations → New rule** | Choose **Weekdays** and **Save snapshot**. Leave the dashboard running for rules to fire. |

**Save documents and drafts first.** Snapshots remember how to reopen supported items. They cannot recover unsaved edits, form contents or private browsing sessions. Some apps keep running in the tray after their windows close.

### Browser connections

Connect each profile you want to include. Chrome and Edge use the bundled Chromium extension. Firefox uses a temporary add-on that needs to be loaded again after a browser restart. Start with two ordinary tabs and try restoring them before closing important work.

[Set up Chrome, Edge or Firefox →](https://github.com/neelrajdev/Plyfinch-Source/blob/main/docs/browser-connections.md)

### Updates and privacy

- **Updates** — Open **Settings → Software updates → Check for updates**. Review the release notes, then choose whether to download. The app verifies the package’s SHA-256 checksum. Daily checks are optional and run only in the dashboard.
- **App discovery** — Scans run when you request them. The optional elevated PowerShell check verifies local app locations. You can decline and add apps yourself.
- **Local storage** — Your encrypted library lives under `%LOCALAPPDATA%\Checkpoint`, including for portable copies. Snapshots can include URLs. Assigned shortcut combinations are stored separately. Uninstalling leaves the library in place.

<details>
<summary>What changed in v0.17.1?</summary>

When a shared network reaches GitHub’s anonymous API limit, Plyfinch can retrieve the release details from a second GitHub endpoint. If an earlier version cannot check for updates, use the [latest release](https://github.com/neelrajdev/Plyfinch/releases/latest). Exit Plyfinch before replacing portable files.

![Settings in v0.17.0 detecting the published v0.17.1 update](https://raw.githubusercontent.com/neelrajdev/Plyfinch-Source/main/docs/images/update-0171.png)

</details>

## How it works

Plyfinch separates the interactive dashboard from the small helper that stays in the tray. A shortcut starts a short-lived process, checks the saved key assignment and launches the requested items. The full dashboard stays closed.

| Component | Implementation |
| --- | --- |
| [Windows dashboard](https://github.com/neelrajdev/Plyfinch-Source/tree/main/Checkpoint) | C# and WPF on .NET 10. Handles workspace editing, automation, themes and recovery. |
| [Snapshot storage](https://github.com/neelrajdev/Plyfinch-Source/blob/main/Checkpoint/Session.cs) | Windows DPAPI protects the index and individual snapshot files for the current user. Large tab collections load on demand. |
| [Native helper](https://github.com/neelrajdev/Plyfinch-Source/blob/main/native/helper.c) | C and Win32 hotkeys. Windows messages wake the tray helper without a polling loop. |
| [Browser bridge](https://github.com/neelrajdev/Plyfinch-Source/blob/main/Checkpoint/Bridge.cs) | JavaScript extensions communicate with the desktop over native messaging and named pipes. |
| [Packaging](https://github.com/neelrajdev/Plyfinch-Source/tree/main/installer) | A WPF setup wizard bundles a WiX MSI. GitHub Actions builds the installer and portable ZIP when the application version changes. |

### Build from source

On Windows x64, install Git, PowerShell 7.3+, the .NET 10 SDK, Python and Node.js. Close any running copy from the build directory before starting.

```powershell
git clone https://github.com/neelrajdev/Plyfinch-Source.git
Set-Location Plyfinch-Source
python -m pip install --target .test/compiler ziglang==0.14.1
./build.ps1
./dist/Plyfinch/Plyfinch.exe
```

See the [development guide](https://github.com/neelrajdev/Plyfinch-Source/blob/main/docs/development.md) for the installer prerequisites, test commands and release workflow.

## Contributing

[Report a bug](https://github.com/neelrajdev/Plyfinch-Source/issues/new) · [Contribute a change](https://github.com/neelrajdev/Plyfinch-Source/blob/main/CONTRIBUTING.md) · [Report a security issue privately](https://github.com/neelrajdev/Plyfinch-Source/security/advisories/new)

Plyfinch is released under the [MIT License](https://github.com/neelrajdev/Plyfinch-Source/blob/main/LICENSE). Bundled fonts and icons retain their [third-party licenses](https://github.com/neelrajdev/Plyfinch-Source/tree/main/Checkpoint/Licenses).
