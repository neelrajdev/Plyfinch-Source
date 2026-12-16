# Plyfinch browser connections

Browser capture is optional. Open Plyfinch from its permanent location, enable only the browser connections you want, and load the matching extension for each browser profile. Edge and Chrome use the same extension files but separate Windows registrations. Enabling or disabling a connection affects your Windows account.

| Browser | Install for testing | Native messaging host |
| --- | --- | --- |
| Chrome 116+ | Open `chrome://extensions`, turn on Developer mode, select **Load unpacked** and choose the published **Chrome** directory. | `local.checkpoint.workspace` |
| Microsoft Edge | Open `edge://extensions`, turn on Developer mode, select **Load unpacked** and choose the same **Chrome** directory. | `local.checkpoint.edge` |
| Firefox 140+ | Open `about:debugging#/runtime/this-firefox`, select **Load Temporary Add-on**, and choose **Firefox/manifest.json**. Repeat after a browser restart. | `local.checkpoint.firefox` |

The Firefox development package is unsigned. Mozilla describes the lifetime of a [temporary installation](https://extensionworkshop.com/documentation/develop/temporary-installation-in-firefox/). Keep the original profile connected until you have tested recovery. Firefox needs the packaged `Plyfinch.Helper.exe`.

1. Close the extension management tab. Open a regular window with two test websites. With Plyfinch running, click the extension icon and confirm the profile appears under the correct browser. Give profiles recognizable names in the extension options.
2. Save a snapshot without closing anything. Confirm it contains only the intended regular tabs. Test restoring a single group and repeating the operation.
3. If upgrading an unpacked extension, use **Reload** to update the worker. If the badge says **OFF**, open Plyfinch, confirm the matching connection is enabled and click the extension icon. A browser restart may be needed to disconnect an already-running host.
4. To remove the feature, disable each connection in Plyfinch and remove the corresponding browser extensions.

## What gets saved

Each connection supplies a local browser-profile ID, display name and tab count. Captures include normal browser windows, HTTP and HTTPS URLs, blank or supported new tabs, tab order, pins, groups, active tabs and window bounds. When switching workspaces, the extension rechecks the tab and group data before requesting closure. Changed windows are skipped. Partial restores open only selected tabs. If the requested set is incomplete, a separate window may contain copies of tabs you already have open.

Private windows are excluded. Local files and unsupported internal pages block capture. Close those tabs or move them to a separate, unselected profile first. Save forms and drafts separately. URLs and group titles can contain sensitive information. Data goes to the local app through native messaging. No web service is needed for this integration.

## Developer notes

The native helper accepts the packaged Chromium extension origin or the Firefox add-on ID and expected manifest filename. Chrome and Edge allow only the configured extension origin in their respective host manifests. A distinct Edge host name prevents an unintended [fallback to Chrome registration](https://learn.microsoft.com/en-us/microsoft-edge/extensions/developer-guide/native-messaging). The Firefox host uses [Mozilla’s native messaging manifest and command-line arguments](https://developer.mozilla.org/en-US/docs/Mozilla/Add-ons/WebExtensions/Native_messaging). The two extension directories share worker, style and options files. Keep these files synchronized.

- `node tests/browsers.cjs` exercises both published worker sources with simulated browser APIs, checks the shared files, extension IDs, new-tab support and profile routing, and verifies private-window and local-file exclusions.
- `node tests/chrome.cjs` uses Playwright Core and Chrome for Testing (`TEST_CHROME`) with a fresh temporary profile. It checks grouped and pinned tabs, skipped windows, repeat restoration, and partial recovery after a single group member survives.
- For an end-to-end browser test, enable the host in an isolated Windows test account, save a group, close it, restore it twice, verify there is only one restored group, and disable the host afterward. Automated worker tests do not touch Windows browser registration.
