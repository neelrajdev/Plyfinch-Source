![Plyfinch for Windows](public/assets/panorama.png)

# Plyfinch for Windows · Development

[Public guide](https://github.com/neelrajdev/Plyfinch) · [Latest release](https://github.com/neelrajdev/Plyfinch/releases/latest) · [Windows builds](https://github.com/neelrajdev/Plyfinch-Source/actions/workflows/windows.yml)

This private repository builds the Windows workspace manager, browser extensions and installer. Only the files listed in the publication script and the packaged downloads go to the public repository.

| Directory | What lives here |
| --- | --- |
| [Checkpoint](Checkpoint) | WPF dashboard, workspace library, update checks and browser extensions |
| [native](native) | Tray hotkeys and browser messaging helper |
| [installer](installer) | Windows setup wizard and self-contained MSI |
| [public](public) | Download page, release notes, screenshots and artwork |
| [tests](tests) | Dashboard, release, browser and installer checks |

## Shipping a Windows release

1. Set `<Version>` in `Checkpoint/Checkpoint.csproj` to a higher three-part version, such as `0.17.2`.
2. Optionally add a matching `## 0.17.2` section to `public/CHANGELOG.md` for release notes. Without an entry, the publisher uses a generic download description. Review the public files for private information.
3. Push or merge to private `main`. [Windows Actions](https://github.com/neelrajdev/Plyfinch-Source/actions/workflows/windows.yml) runs tests and builds both packages. A new stable version publishes approved documentation, the installer, portable ZIP and SHA-256 checksums to [Plyfinch](https://github.com/neelrajdev/Plyfinch/releases). Existing stable versions are skipped. Pull requests only run checks.

### Check a published version

Run [Verify published update in Settings](https://github.com/neelrajdev/Plyfinch-Source/actions/workflows/check-update.yml) on main. It checks the original v0.17.0 portable archive against its pinned hash, opens its Settings page with an isolated library, clicks **Check for updates** and saves the dialog as a private test artifact. It never installs an update.

Run `dotnet run --project tests -c Release -- verify-release` to download and verify both public packages. The updater can read `update.json` from the release when GitHub limits anonymous API requests. Check the version, sizes and hashes against the public release.

### Publishing credentials

Create a [fine-grained token](https://github.com/settings/personal-access-tokens/new?name=Plyfinch%20Releases&target_name=neelrajdev&expires_in=90&contents=write) limited to **Only select repositories → neelrajdev/Plyfinch** with **Contents → Read and write**. Store it as `PLYFINCH_RELEASE_TOKEN` in [Plyfinch-Source Actions secrets](https://github.com/neelrajdev/Plyfinch-Source/settings/secrets/actions). Renew before expiry. Never commit the value.

To test access, select **Run workflow** on main and leave **Check release credentials without publishing** enabled. The check uses a dry run against the public clone. Rerun a failed push job after fixing the secret.

### Local builds

Use Windows x64, PowerShell 7.3+, .NET SDK 10 with Windows desktop support, .NET Framework 4.8 developer tools, Node.js, Git, GitHub CLI and Zig 0.14.1. For an isolated Zig install run `python -m pip install --target .test/compiler ziglang==0.14.1`. WiX is restored by the build. Run `./tools/pack.ps1` to build and test locally. The legacy `publish.ps1` script also pushes to main, so use ordinary Git pushes for hosted releases.

The public package includes the browser extension files and background checker needed at runtime. The repository, build workflow and test harness remain private. The app checks stable releases through Settings. Automatic checks are opt-in. A ZIP requires manual extraction after verification.

Plyfinch helps you put one desktop aside and pick up another.

## Install on Windows x64

Open **Plyfinch-Setup.exe** on Windows 10 (22H2) or Windows 11. Choose an empty installation folder or accept the default in your local Programs folder. Browse adds a Plyfinch subfolder to the parent you choose. You can also type the exact destination. Choose whether to add a desktop shortcut, then press **Install**. The setup program uses Windows' built-in .NET Framework 4.8 and includes the .NET 10 desktop runtime for offline installation. It installs for your account and creates a Start menu shortcut.

Close any portable copy before launching the installed app. Browser connections are opt-in. If moving from a portable copy, reconnect under **Settings → Browser connections** and reload unpacked extensions from the new installation folder. To remove the app, disconnect browser connections first, close Plyfinch and select **Plyfinch → Uninstall** under Windows **Installed apps**. Your encrypted workspaces and settings stay in %LOCALAPPDATA%\Checkpoint.

**Portable ZIP** users need the .NET 10 Desktop Runtime. Extract the ZIP to a permanent folder and run **Plyfinch.exe**. Keep the helper, CheckBackground.bat, DLLs, configuration files, Licenses and browser folders together.

To build the offline installer from source, run `pwsh -File .\installer\build.ps1` with the normal build prerequisites on Windows x64. The script restores WiX and the runtime packages and produces `dist\Plyfinch-Setup.exe`. Increment the application version for a new release.

## App discovery and shortcuts

- The installer animates a layered 3D workspace emblem during setup. It follows Windows animation preferences.
- **Discover apps** requests Windows approval to run the embedded read-only PowerShell verifier. Decline to keep standard discovery. The verifier checks local executable headers and App Paths registrations, or matches packaged app IDs and install folders against AppX manifests. Only local results return to Plyfinch. It does not check publisher trust. Search results show Windows icons and the latest check status. Missing and invalid entries are excluded. Path conflicts need review and are left out of automatic suggestions.
- **Launch shortcut** in workspace or project details records Ctrl + Alt, Ctrl + Shift or Ctrl + Alt + Shift with a letter or number. Press Save shortcut. View assignments in Settings. Shortcuts use the same Launch action as the button and work across Windows with the dashboard open, minimized or in the sign-in tray. Open this version once to cache your shortcut combinations. They pause during gaming, interrupted recovery and dialogs.

## Projects, launch buttons and first setup

On the first normal launch, choose **Discover my apps** or **Skip scan**. Discovery reads Start menu shortcut targets, Windows app registrations, packaged app IDs and common installation paths for VS Code, Terminal and Spotify. It caches app names and paths in your local encrypted library and suggests categories for recognised apps. No periodic installed-app scans run. **Settings → Discover apps** refreshes the list and adds missing categories. **Forget list** leaves saved workspaces and manually added apps intact.

Choose **Skip startup** for manual use. **Enable tray** uses only the native icon at sign-in. Click the icon for dashboard features such as automation rules. **Enable dashboard** opens the full app. Change this in Settings. Turn startup off before moving a portable copy.

1. Create or open **Development** and choose **New project → Portfolio**. Workspace and project names are unique across the library.
2. Pick VS Code in **Choose an app**, then **Open with folder** and choose your source directory. Pick Spotify and press **Add app**. You can use **Browse for app** without discovery.
3. Return to **Projects**. Select the project card to open details, use its pencil to edit launch items, or use the palette in details to name its launch action and select an icon and matching color.
4. **Launch** requests only that card’s items. The main button never launches its children. Use **Switch workspace** in details when you want a preview with optional saving and closing. Removing a main workspace promotes its projects and preserves their snapshots.

## Sidebar layouts

The floating dock highlights the active page. Hover over an icon to read its name. Live CPU and RAM meters sit below the dock. Use the button at the bottom to expand the full sidebar. The button beside the logo returns to the dock. Press **Ctrl+B** or open **Settings → Sidebar** to switch from either layout. The app remembers the layout locally. **Reduce motion** makes these changes immediate.

## Upgrading from Checkpoint

Plyfinch 0.12 is the new name for Checkpoint. Close the old dashboard before starting **Plyfinch.exe**. Your encrypted library, including themes, stays in the existing Checkpoint folder. Previously downloaded .checkpoint-theme.json files still work.

If you used the browser extensions, use **Settings → Browser connections → Manage** to enable each connection from the new location. Reload the unpacked extension from the new browser folder. Browser identifiers have stayed the same. Check the profile and try a snapshot before closing tabs.

## Features introduced in 0.11

- **Settings → Choose theme** previews six illustrated landscapes. The foreground and sky move at different speeds when you move over Home or Running apps. The scene settles when the pointer stops. Imported themes generate a landscape from the two colors in the JSON file.
- The CPU and memory bars and numeric readings ease between two-second samples. The dashboard stops sampling when minimized. **Settings → Reduce motion** keeps the landscape still and updates readings immediately.
- The Guide shows full descriptions directly. Remaining tooltips use the current theme.
- Built-in scenes use bundled sky and foreground images. Imported scenes are drawn locally. No wallpapers, online services or additional background processes are needed.

## Features introduced in 0.10

- **History → Delete all** shows a count, asks for confirmation and removes every snapshot across all pages, including automatic saves and the previous switch snapshot. It keeps workspaces and open apps. Finish interrupted recovery or gaming first.
- **Guide** explains the controls and includes examples of app triggers, browser setup and selective restore. Choose **How rules work** in Automations or **Setup guide** in Browsers for the relevant chapter.
- **Settings → Choose theme** has four dark palettes and two light palettes. Select a preview to apply it. Settings switches and cycle buttons keep the current scroll position.
- **Import theme** accepts a small JSON file. Try **Glacier.plyfinch-theme.json** in the release folder. Choose **Restart now** or **Later**. Save changed checkmarks to a workspace first. Plyfinch reloads your saved selection on restart.
- Custom theme files support version 1, a unique name of up to 26 characters, and two opaque hex colors called background and accent. Use a very dark background with a bright accent, or a very light background with a dark accent. The app checks contrast and generates the remaining colors. Extra fields, scripts, resources and files larger than 8 KB are rejected.

## Start here

1. On **Running apps**, refresh the list and check two apps you can safely reopen. Choose **Save snapshot** to capture them and leave them running. Open **History** to review the result.
2. For a routine you will use again, choose **Workspaces → Templates** and pick a starting point such as Study or Development. Review the suggested running apps. You can also create a workspace directly from checked items.
3. On **Home**, use the pencil on your workspace card. Under **Launch items → Manage**, add the app, folder, document, VS Code project or Windows Terminal directory you want to open. Use **Write note** to leave yourself a reminder. Drag cards on Home to change their order.
4. Choose **Switch** to preview what stays open, what will be saved and what will open. Save documents and web forms separately first. Clear **Close outgoing items after saving** to keep everything open. Plyfinch saves and verifies the outgoing selection before requesting any closes. Unchecked items and shared apps stay open.
5. To go back, review your recent snapshots on **Home** or **History**. Use **Choose items** to reopen a subset, such as an app, folder, browser window or group. The original snapshot stays available.

## Workspaces and snapshots

- **Running apps** lists open apps, accessible Explorer folders, background processes and connected browser profiles. **Save desktop** on Home selects the available items here for review. Uncheck anything you want to leave out before saving.
- A **workspace** (previously a profile) remembers a reusable selection, launch items and a note. **Apply** checks matching running items. **Open** or **Switch** can launch missing items. Use **Update workspace** to remember changes to the selection.
- A **snapshot** (previously a session) records a point in time. It can belong to a workspace or stand alone. When your selection changes, review the update checkbox in the save dialog. Leave it off to keep your saved selection unchanged. Manual saves remain in History until you delete them.
- In **Workspaces**, switch between list and grid view. Open a card to compare the saved selection and latest snapshot. Search by name, URL or tab group. Renaming a workspace keeps its history linked. Deleting any workspace, including Default, keeps the snapshots. Deleting a snapshot permanently removes that copy.

## Everyday use

- **Quick actions** searches workspaces and recent snapshots. While the dashboard runs, press **Ctrl + Shift + Space**. If another app uses that shortcut, use the Home button or choose **Ctrl + Alt + Space** in Settings. You can also disable it.
- **Automations** can save a snapshot or suggest a change when an app starts or exits, a display connects or disconnects, power changes, or a scheduled time arrives. Enter meeting times manually. Rules require the dashboard to be running and pause in gaming mode. No rule force-closes applications.
- **Settings** offers compact view, a theme gallery, reduced motion, optional automatic snapshots and retention limits. The optional Windows sign-out capture uses the last scanned selection of ordinary apps and folders. It cannot save browser tabs and may be interrupted by shutdown.
- **Insights** uses local snapshot counts and process memory readings. Working sets can include shared memory more than once. They do not predict how much RAM will be freed.

## Gaming and background apps

Use **Running apps → Start gaming** to save the selected items and request closure. Respond to any prompts in your apps. **View saved items → Check again** repeats the status check. Use **Restore workspace** after playing or **End mode** to keep the snapshot in History without restoring it.

Plyfinch runs **CheckBackground.bat** in a hidden console. Windows PowerShell checks the selected executable paths in your Windows session. Plyfinch takes a second process sample. **Closed · verified** means both checks found that executable absent. **Running in background** means the executable was present without a visible main window. Separately named helpers and services are outside this check. Some tray apps require manual exit. If a check is unavailable, verify in Task Manager. Plyfinch never force-kills processes, disables services or changes startup preferences.

**Minimize to tray** during gaming unloads the dashboard and leaves a small Plyfinch icon and one helper per connected browser profile. Click the Plyfinch icon to reopen. Regular minimize allows a quick taskbar restore for 1.5 seconds before unloading in gaming mode. **Quit to play** exits Plyfinch after verifying the save. Reopen the app and reconnect browsers before restoring. Outside gaming, minimizing keeps the dashboard ready.

## Browsers and restore limits

In **Settings → Browser connections → Manage**, enable only the browsers you want, then load the matching extension in each profile. Chrome and Edge use the Chrome folder with separate registrations. Firefox uses a temporary add-on that needs reloading after each browser restart. See **browser-connections.md** in the release folder or the source docs folder. Reload existing unpacked extensions after upgrading and re-enable the host if you move the app.

Only regular browser windows are supported. Unsupported internal pages and local files can block capture. Save drafts separately. URLs and group names can contain sensitive information. Changed windows can be skipped during closing. Partial restoration may open a separate window.

Desktop programs decide which windows, documents and internal state they restore. Pin projects explicitly. Reopening a project can create another window. New snapshots can preview window placement and account for disconnected monitors. Positioning is best effort. Some packaged, elevated, hidden and multi-tab windows are excluded.

## Local storage

Plyfinch keeps its index in %LOCALAPPDATA%\Checkpoint\library.bin and stores each snapshot separately in the adjacent sessions directory. Keep both together. Windows DPAPI encrypts them for the current user. Back up the entire directory with Plyfinch closed before upgrading. Existing profiles and sessions appear as workspaces and snapshots. There is no cloud sync.

### Build and tests

From the source directory on Windows with the .NET 10 SDK and Zig 0.14.1 run `./build.ps1`. A local SDK in `.sdk` and a Zig compiler installed with `python -m pip install --target .test/compiler ziglang==0.14.1` are also supported.

- `dotnet run --project tests -c Release` checks the vault, app lifecycle with a disposable test window, pipe handshake and dashboard controls. Run with Plyfinch closed.
- `./tests/memory.ps1` uses an isolated library of 80 sessions with 1,000 saved tab records, 40 applications, 15 folders and 10 background entries per session. It cycles through workspace categories, scrolling, searching and closing 20 times, measures the process working set and CPU time, then verifies tray reconnect and full exit. This test does not launch the listed apps or load websites. Requires Node.js and PowerShell 7 with Plyfinch closed.
- `npm install --no-save playwright-core pngjs` installs development-only tools. Set `TEST_CHROME` to a Chrome for Testing executable, then run `node tests/chrome.cjs` to exercise an isolated profile. Run `tools/landscapes.ps1` after a build to regenerate scenes. The logo source is `brand/plyfinch.svg`. Install @resvg/resvg-js@2.6.2 and opentype.js@1.3.4 and run `node tools/brand.cjs` to generate the icons and outlined wordmarks.

### References

[WPF UI](https://github.com/lepoco/wpfui) and [Files](https://github.com/files-community/Files) informed the layout. [WinUI Gallery](https://github.com/microsoft/WinUI-Gallery) informed the theme and control design. The app bundles [Inter](https://github.com/rsms/inter) and vector icons from [Lucide](https://github.com/lucide-icons/lucide). License notices are in the Licenses folder. To regenerate Icons.xaml, install lucide-static@1.91.0 and run `node tools/icons.cjs`. Chrome integration follows the [native messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging) and [tab group](https://developer.chrome.com/docs/extensions/reference/api/tabGroups) APIs.

