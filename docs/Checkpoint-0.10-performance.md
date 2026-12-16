# Checkpoint 0.10.0 · Windows x64

**13 December 2026** · Release build · [Raw measurements](memory-010.log)

The gaming tray and one connected browser relay used **15.05 MiB** combined. The dashboard peaked at **186.3 MiB** during repeated browsing and searches. The empty published dashboard used 150.6 MiB five seconds after opening.

## Comparison with 0.9.0

| Working set | 0.9.0 | 0.10.0 | Change |
| --- | ---: | ---: | ---: |
| Dashboard at start of stress test | 154.1 MiB | 157.1 MiB | +3.0 MiB |
| Browsing 1,000 tab records | 170.7 MiB | 171.4 MiB | +0.7 MiB |
| Peak during 20 cycles | 183.3 MiB | 186.3 MiB | +3.0 MiB |
| Settled after closing the popup | 175.4 MiB | 180.1 MiB | +4.7 MiB |
| Gaming tray | 9.25 MiB | 9.25 MiB | 0.00 MiB |
| One browser relay | 6.54 MiB | 5.80 MiB | −0.74 MiB |
| Gaming tray and relay | 15.79 MiB | 15.05 MiB | −0.74 MiB |

These are single runs on this PC. Small changes can reflect normal Windows memory variation. Working set includes shared pages. Combined private memory for the gaming tray and relay was 2.51 MiB. Regular minimize keeps the dashboard available. Use **Minimize to tray** during gaming to unload it.

## Workload and checks

The isolated library contained 80 snapshots, each with 1,000 synthetic tabs in 50 groups, 40 applications, 10 background entries and 15 folders. This exercised saved data and the interface. It did not launch 80,000 live tabs or measure game frame rates.

- The test opened and closed the animated workspace panel 20 times. Each cycle switched categories, scrolled to the final tab, and searched by group and URL. It verified that offscreen rows were virtualized and the extra animation layers were released.
- The process used 3.172 CPU seconds for the 20 cycles, averaging 158.6 ms of CPU time per cycle. This includes drawing, searching and testing. It is not click latency. The open popup recorded 0 ms of CPU time over a five-second idle sample.
- One popup reference remained after diagnostic garbage collection, within the test limit of one. This short run does not establish long-term memory behavior.
- Both tray helpers recorded zero CPU time in a three-second idle sample. The relay passed the 1,000-tab message check before and after reconnecting. Full exit and recovery passed.
- The Windows regression suite passed, including scroll retention, six palette checks, custom theme import, restart deferral, cancelling and confirming bulk deletion, and protection of active recovery data. The test selected Later and applied the imported palette separately. It did not exercise automatic relaunch through Restart now.
- All 24 archive entries matched the published files. After reopening the installed build, the app displayed Home. The local library had zero workspaces, zero snapshots and zero snapshot files. The existing 15-minute auto-save preference remained enabled.

To reproduce the load test, close Checkpoint and run **tests/memory.ps1** from the source directory. The helper checks require the application to be closed.

[Previous run](superpowers/plans/2026-12-13-workspaces.md) · [Example theme](Glacier.checkpoint-theme.json)

