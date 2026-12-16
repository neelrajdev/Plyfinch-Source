# Contributing to Plyfinch

Open issues and pull requests in [Plyfinch-Source](https://github.com/neelrajdev/Plyfinch-Source). The separate [Plyfinch](https://github.com/neelrajdev/Plyfinch) repository distributes Windows releases and mirrors the user documentation.

## Report a problem

Include the Windows and Plyfinch versions, whether you used the installer or ZIP, steps to reproduce, and the expected and actual results. For a browser issue, include the browser version and test with ordinary example pages.

Remove account names, URLs and personal file paths from screenshots and logs. Keep your encrypted library, browser profile and credentials private. For a potential vulnerability, follow the [security policy](https://github.com/neelrajdev/Plyfinch-Source/blob/main/SECURITY.md).

## Work on a change

1. Fork the source repository, create a branch and follow the [development guide](https://github.com/neelrajdev/Plyfinch-Source/blob/main/docs/development.md) on Windows x64.
2. Keep the change focused and follow nearby code conventions. Use disposable apps and folders to test close or restore behavior. Check that cancelling a dialog leaves user data intact.
3. Run the relevant checks. The two baseline suites run from the repository root.

```powershell
dotnet run --project tests -c Release -- ci
node tests/browsers.cjs
```

For dashboard changes, close Plyfinch first and run `dotnet run --project tests -c Release`. Include a screenshot using sample data and describe the tests you ran. For tray changes, check behavior at sign-in, in gaming mode and after the dashboard takes over.

4. Open a pull request against `main`. Describe the user-visible change and any limitations. Keep generated binaries and local SDKs out of the commit. Version changes trigger publication on main, so leave the version unchanged for ordinary fixes.

## Documentation

The root README, license, contribution and security policies, and `docs/browser-connections.md` are shared with the release repository. Add artwork to `public/assets` and list new release assets explicitly in `tools/release.ps1`. Use synthetic data for screenshots.
