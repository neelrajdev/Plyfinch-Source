# Development and releases

## Shipping a Windows release

1. Set `<Version>` in `Checkpoint/Checkpoint.csproj` to a higher three-part version, such as `0.17.2`.
2. Optionally add a matching `## 0.17.2` section to `public/CHANGELOG.md` for release notes. Without an entry, the publisher uses a generic download description. Review the public files for private information.
3. Push or merge to `main` in Plyfinch-Source. [Windows Actions](https://github.com/neelrajdev/Plyfinch-Source/actions/workflows/windows.yml) runs tests and builds both packages. A new stable version publishes approved documentation, the installer, portable ZIP and SHA-256 checksums to [Plyfinch](https://github.com/neelrajdev/Plyfinch/releases). Existing stable versions are skipped. Pull requests only run checks.

### Check a published version

Run [Verify published update in Settings](https://github.com/neelrajdev/Plyfinch-Source/actions/workflows/check-update.yml) on main. It checks the original v0.17.0 portable archive against its pinned hash, opens its Settings page with an isolated library, clicks **Check for updates** and saves the dialog as a test artifact. It never installs an update.

Run `dotnet run --project tests -c Release -- verify-release` to download and verify both public packages. The updater can read `update.json` from the release when GitHub limits anonymous API requests. Check the version, sizes and hashes against the public release.

### Publishing credentials

Create a [fine-grained token](https://github.com/settings/personal-access-tokens/new?name=Plyfinch%20Releases&target_name=neelrajdev&expires_in=90&contents=write) limited to **Only select repositories → neelrajdev/Plyfinch** with **Contents → Read and write**. Store it as `PLYFINCH_RELEASE_TOKEN` in [Plyfinch-Source Actions secrets](https://github.com/neelrajdev/Plyfinch-Source/settings/secrets/actions). Renew before expiry. Never commit the value.

To test access, select **Run workflow** on main and leave **Check release credentials without publishing** enabled. The check uses a dry run against the public clone. Rerun a failed push job after fixing the secret.

### Local builds

Use Windows x64, PowerShell 7.3+, .NET SDK 10 with Windows desktop support, .NET Framework 4.8 developer tools, Node.js, Git, GitHub CLI and Zig 0.14.1. For an isolated Zig install run `python -m pip install --target .test/compiler ziglang==0.14.1`. WiX is restored by the build. Run `./tools/pack.ps1` to build and test locally. Use a normal Git push for releases. The optional `publish.ps1` wrapper updates the version, runs tests and pushes tracked changes.

### Build and tests

From the source directory on Windows with the .NET 10 SDK and Zig 0.14.1 run `./build.ps1`. A local SDK in `.sdk` and a Zig compiler installed with `python -m pip install --target .test/compiler ziglang==0.14.1` are also supported.

- `dotnet run --project tests -c Release` checks the vault, app lifecycle with a disposable test window, pipe handshake and dashboard controls. Run with Plyfinch closed.
- `./tests/memory.ps1` uses an isolated library of 80 sessions with 1,000 saved tab records, 40 applications, 15 folders and 10 background entries per session. It cycles through workspace categories, scrolling, searching and closing 20 times, measures the process working set and CPU time, then verifies tray reconnect and full exit. This test does not launch the listed apps or load websites. Requires Node.js and PowerShell 7 with Plyfinch closed.
- `npm install --no-save playwright-core pngjs` installs development-only tools. Set `TEST_CHROME` to a Chrome for Testing executable, then run `node tests/chrome.cjs` to exercise an isolated profile. Run `tools/landscapes.ps1` after a build to regenerate scenes. The logo source is `brand/plyfinch.svg`. Install @resvg/resvg-js@2.6.2 and opentype.js@1.3.4 and run `node tools/brand.cjs` to generate the icons and outlined wordmarks.

### References

[WPF UI](https://github.com/lepoco/wpfui) and [Files](https://github.com/files-community/Files) informed the layout. [WinUI Gallery](https://github.com/microsoft/WinUI-Gallery) informed the theme and control design. The app bundles [Inter](https://github.com/rsms/inter) and vector icons from [Lucide](https://github.com/lucide-icons/lucide). License notices are in the Licenses folder. To regenerate Icons.xaml, install lucide-static@1.91.0 and run `node tools/icons.cjs`. Chrome integration follows the [native messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging) and [tab group](https://developer.chrome.com/docs/extensions/reference/api/tabGroups) APIs.
