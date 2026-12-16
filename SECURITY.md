# Security policy

## Report a vulnerability

Use [GitHub private vulnerability reporting for Plyfinch](https://github.com/neelrajdev/Plyfinch-Source/security/advisories/new). Avoid posting sensitive findings in a public issue or pull request.

Include the affected version, Windows build, installer or portable package, and a minimal reproduction using disposable files and browser profiles. Describe what you expected, what happened and which data or actions were affected.

Do not attach a real workspace library, authentication credentials, personal URLs, browser profiles or unredacted process listings.

## Download and update checks

The [Windows release page](https://github.com/neelrajdev/Plyfinch/releases/latest) provides the installer, portable ZIP and SHA-256 checksums. The current packages are unsigned. Checksums can detect a file mismatch but do not establish publisher identity. Include the file name and observed hash if reporting a mismatch.

## Local data

Saved workspaces and snapshots can contain URLs, app paths and folder names. Plyfinch protects the library with Windows DPAPI for the current Windows account. Programs running as the same account may be able to read that data. The tray helper stores shortcut combinations separately so it can register them without loading the library.
