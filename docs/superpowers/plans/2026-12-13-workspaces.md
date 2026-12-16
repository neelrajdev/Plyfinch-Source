# Checkpoint workspaces implementation plan

**Goal** — Turn the gaming utility into an everyday Windows workspace manager.

**Architecture** — Keep the native tray and WPF dashboard. Extend the DPAPI index with optional metadata, store large tab payloads only in snapshot bodies, and preserve the original profile keys for upgrades.

**Tech stack** — .NET 10, WPF, Windows native messaging, JavaScript and Zig.

**Spec** — [Checkpoint product vision](../../../Checkpoint-Product-Vision.pdf), pages 2–7. Skip commercial services and launch work. No forced closes, silent registrations or automatic uploads.

## 1. Workspace migration and navigation
- [x] In Session.cs retain the original index keys, add optional settings, notes, launch targets, rule and ordering data. Verify round trips with legacy saves and test-only vaults.
- [x] In MainWindow, Profiles and Home, separate Home from Running apps. Keep the gaming recovery route. Test each page at 880 and 1100 pixels.

## 2. Switching and recovery
- [x] Compute selected, shared and incoming sets using Target.Key, confirm actual closures, save and verify a recoverable checkpoint first. Never close unselected apps.
- [x] Support restoring items or tab groups without mutating the saved body, a keyboard launcher and resume notes. Verify selective restore, gaming, undo, cancel and repeated launches.

## 3. Daily use
- [x] Add opt-in schedules, snapshots, retention, local insights, appearance and privacy settings. Ensure automated cleanup only targets automatic saves.
- [x] Add desktop launch items, browser-specific registration and monitor handling. Test with isolated fixtures. Keep real browser settings unchanged.

## 4. Release checks
- [x] Run the following from the workspace. Confirm that tests pass, profile browsing releases resources, the tray and one relay fit the idle target and the archive contains each extension.

```powershell
.\.sdk\dotnet.exe run --project tests -c Release
.\build.ps1
.\tests\memory.ps1
```

Keep the existing build available for rollback. This directory is not a Git checkout.

## Verification on 13 December 2026

Checkpoint 0.9.0 for Windows x64 passed the Release smoke tests and the browser worker tests. Chrome for Testing used an isolated profile. Edge and Firefox used simulated APIs. Live Edge and Firefox installs and a physical monitor disconnect remain untested. The published dashboard opened on Home. The original encrypted index and all seven snapshot files had identical SHA-256 hashes before and after startup. All 22 archive entries matched the published directory. The previous release remains in .test/Checkpoint-061-backup.zip.

### Large history test

The test library held 80 snapshots with 1,000 synthetic tab records, 40 applications, 10 background entries and 15 folders each. These measurements cover Checkpoint processes only. The test did not load 80,000 pages or run the applications listed in the snapshots.

| Stage | Working set |
| --- | ---: |
| Dashboard at start of inspection | 154.1 MiB |
| Viewing a snapshot with 1,000 tabs | 170.7 MiB |
| Peak across 20 popup and search cycles | 183.3 MiB |
| Settled after inspection | 175.4 MiB |
| Gaming tray | 9.25 MiB |
| One native browser relay | 6.54 MiB |
| Gaming tray and relay together | 15.79 MiB |

Both helpers recorded 0 CPU seconds during the three-second idle sample. Summed working sets may include shared pages more than once. The native relay reconnected, exchanged a 1,000-tab message, then exited. Full exit and encrypted recovery checks passed. The low idle figure requires gaming tray mode. Normal minimize keeps the dashboard in memory.
