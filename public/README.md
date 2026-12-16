<p align="center">
  <img src="https://raw.githubusercontent.com/neelrajdev/Plyfinch/main/assets/panorama.png" width="100%" alt="Plyfinch — Your workspace, one shortcut away">
</p>

<p align="center">
  <strong>Open your apps and project folders together. Save today’s tabs and windows for later.</strong><br>
  Windows 10 (22H2) and Windows 11 · x64
</p>

<p align="center">
  <a href="https://github.com/neelrajdev/Plyfinch/releases/latest/download/Plyfinch-Setup.exe"><img src="https://raw.githubusercontent.com/neelrajdev/Plyfinch/main/assets/installer.png" width="285" alt="Download the standalone installer with the runtime included"></a>
  &nbsp;
  <a href="https://github.com/neelrajdev/Plyfinch/releases/latest/download/Plyfinch-win-x64.zip"><img src="https://raw.githubusercontent.com/neelrajdev/Plyfinch/main/assets/portable.png" width="285" alt="Download the portable ZIP, requires .NET 10 Desktop Runtime"></a>
</p>

<p align="center">
  <a href="https://github.com/neelrajdev/Plyfinch/releases/latest">Latest release</a> &nbsp; · &nbsp;
  <a href="https://github.com/neelrajdev/Plyfinch/releases/latest/download/SHA256SUMS.txt">Checksums</a> &nbsp; · &nbsp;
  <a href="https://github.com/neelrajdev/Plyfinch/blob/main/browser-connections.md">Connect a browser</a> &nbsp; · &nbsp;
  <a href="https://github.com/neelrajdev/Plyfinch/issues/new">Get help</a>
</p>

## Start with a project

Imagine you have two websites on the go. **Portfolio** needs VS Code pointed at one folder and Spotify for music. **Client website** needs a different folder and a terminal. Put both projects in **Development** and give each its own launch button.

![Development workspace with a Portfolio project ready to launch and a second project ready to configure](https://raw.githubusercontent.com/neelrajdev/Plyfinch/main/assets/projects.png)

1. **Install Plyfinch.** Use the [standalone setup](https://github.com/neelrajdev/Plyfinch/releases/latest/download/Plyfinch-Setup.exe) for a Start menu shortcut and a choice of installation folder. For the [portable ZIP](https://github.com/neelrajdev/Plyfinch/releases/latest/download/Plyfinch-win-x64.zip), install the [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0), extract the whole archive and open `Plyfinch.exe`.
2. **Choose your apps.** Select **Discover my apps** to get suggested workspaces, or **Skip scan** and create **Development** yourself. You can add apps manually either way.
3. **Build Portfolio.** Open **Development → New project**. Name it **Portfolio**, choose VS Code, then **Open with folder**. Pick your project folder and add Spotify separately.
4. **Give it a key.** Open the project details, select **Set shortcut** and press <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Shift</kbd> + <kbd>P</kbd>. Save the shortcut and try it. Portfolio opens without launching the other project or closing your existing apps.

**Want that shortcut at sign-in?** Choose **Settings → Start with Windows → Tray**. The lightweight helper listens for assigned shortcuts while the dashboard stays closed. Gaming and recovery pause workspace shortcuts.

## What should I save?

| You want to… | Choose | What you get |
| --- | --- | --- |
| Open the same tools every morning | **Workspace** | A reusable list of apps, files and folders. |
| Start one specific setup inside a workspace | **Project** | Its own launch items, button and optional shortcut. |
| Remember today's open windows and tabs | **Running apps → Save snapshot** | A dated entry in **History**. Everything stays open. |
| Bring back only part of yesterday’s setup | **History → Choose items** | Select the apps, folders or browser groups to restore. |
| Move from one task to another | **Switch workspace** | A preview of what will open, what stays and what you can save and close. |

### Take a break without losing your place

Save your documents and drafts first. In **Running apps**, check the items you want to put away, then choose **Start gaming**. Plyfinch saves a recovery snapshot before asking those apps to close. Review any prompts and use **Check again** if an app stays in the tray.

When you return, click the Plyfinch tray icon and choose **Restore workspace**. For a single window or group of tabs, open the snapshot in **History** instead.

> **Browser tabs are opt-in.** Connect each profile using the [Chrome, Edge and Firefox guide](https://github.com/neelrajdev/Plyfinch/blob/main/browser-connections.md). Try a small snapshot before closing important tabs. Private windows, unsaved edits and form contents cannot be recovered.

## Make it yours

<p align="center">
  <img src="https://raw.githubusercontent.com/neelrajdev/Plyfinch/main/assets/home.png" width="79%" alt="The home dashboard with the Iris theme and floating navigation dock">
</p>

- **Quick actions** — Press <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>Space</kbd> while the dashboard runs to find a workspace or recent snapshot.
- **Automations** — Try **New rule → Weekdays** and pick **Save snapshot** for an end-of-day backup of your checked items. Leave the dashboard running for rules to fire.
- **Appearance** — Choose a landscape in **Settings → Themes**, turn on **Reduce motion**, or press <kbd>Ctrl</kbd> + <kbd>B</kbd> to expand the dock.

## Installation, privacy and updates

<details>
<summary><strong>Which download should I use? Why does Windows show an unknown publisher?</strong></summary>

The installer includes the desktop runtime and installs for your Windows account. The ZIP lets you choose where to keep the app files. Keep the helper, browser folders and libraries together. GitHub’s automatic source archives contain the public documentation.

![Plyfinch installer showing installation progress](https://raw.githubusercontent.com/neelrajdev/Plyfinch/main/assets/setup.png)

The Windows builds are unsigned. To check the file you downloaded, run the matching PowerShell command in your downloads folder and compare the result with [SHA256SUMS.txt](https://github.com/neelrajdev/Plyfinch/releases/latest/download/SHA256SUMS.txt).

```powershell
Get-FileHash .\Plyfinch-Setup.exe -Algorithm SHA256
Get-FileHash .\Plyfinch-win-x64.zip -Algorithm SHA256
```

</details>

<details>
<summary><strong>What does discovery read, and where is my data stored?</strong></summary>

Discovery checks local Start menu shortcuts, Windows app registrations and common install paths. You can decline the optional elevated PowerShell location check. Discovery runs when you request it.

Your encrypted library stays under `%LOCALAPPDATA%\Checkpoint` for your Windows account, including when you use the portable version. Snapshots may contain URLs. The tray keeps key combinations in a separate local file. Uninstalling Plyfinch leaves your library in place.

</details>

<details>
<summary><strong>How do I get the next version?</strong></summary>

Open **Settings → Software updates → Check for updates**. Review the release notes before downloading. Plyfinch verifies the file against the published SHA-256 checksum. Installed copies offer to run setup. For portable copies, exit Plyfinch and extract the verified ZIP before reopening.

Daily checks are optional and run only with the dashboard open. If an older version cannot reach GitHub, use the [latest release](https://github.com/neelrajdev/Plyfinch/releases/latest) directly.

</details>

---

**Need help?** Open **Guide** in the app or [report a problem](https://github.com/neelrajdev/Plyfinch/issues/new) with your Windows version, Plyfinch version and steps to reproduce. Remove personal paths and URLs from screenshots. Keep your library private.
