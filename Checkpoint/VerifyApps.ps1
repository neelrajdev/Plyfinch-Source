# Read-only second pass. This script is embedded at build time.
# Only an app-generated pipe identifier is substituted. Paths are never parsed as commands.
$ErrorActionPreference = 'Stop'
$PSModuleAutoLoadingPreference = 'None'
$channel = [IO.Pipes.NamedPipeClientStream]::new('.', 'PLYFINCH_PIPE_ID', [IO.Pipes.PipeDirection]::InOut,
    [IO.Pipes.PipeOptions]::None, [Security.Principal.TokenImpersonationLevel]::Identification)
$channel.Connect(5000)
try {
    $reader = [IO.BinaryReader]::new($channel, [Text.Encoding]::UTF8, $true)
    $writer = [IO.BinaryWriter]::new($channel, [Text.Encoding]::UTF8, $true)
    $count = $reader.ReadInt32()
    if ($count -lt 0 -or $count -gt 12000) { throw 'Unexpected app count.' }
    $packages = $null
    function Test-RegisteredApp([string]$path) {
        if ($path -notmatch '^[A-Za-z]:\\' -or $path.Substring(3) -match '[:*?"<>|]' -or
            [IO.Path]::GetExtension($path) -ine '.exe' -or [IO.Path]::GetFullPath($path) -ine $path) { return 'Invalid' }
        $drive = [IO.DriveInfo]::new($path.Substring(0,3))
        if ($drive.DriveType -ne [IO.DriveType]::Fixed) { return 'Unchecked' }
        if (![IO.File]::Exists($path)) { return 'Missing' }
        # Check that the file really has a Windows executable header without loading or starting it.
        $file = [IO.File]::Open($path,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::ReadWrite)
        try {
            $binary = [IO.BinaryReader]::new($file)
            if ($file.Length -lt 64 -or $binary.ReadUInt16() -ne 0x5a4d) { return 'Invalid' }
            $file.Position = 60
            $offset = $binary.ReadUInt32()
            if ($offset -gt $file.Length - 24) { return 'Invalid' }
            $file.Position = $offset
            if ($binary.ReadUInt32() -ne 0x4550) { return 'Invalid' }
        } finally { $file.Dispose() }
        $filename = [IO.Path]::GetFileName($path)
        $conflict = $false
        foreach ($hive in @('CurrentUser','LocalMachine')) {
            foreach ($view in @('Registry64','Registry32')) {
                $base = [Microsoft.Win32.RegistryKey]::OpenBaseKey($hive,$view)
                try {
                    $key = $base.OpenSubKey('SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\' + $filename)
                    if ($null -eq $key) { continue }
                    try { $registered = ([string]$key.GetValue('')).Trim().Trim('"') }
                    finally { $key.Dispose() }
                    if ($registered -ieq $path) { return 'Confirmed' }
                    if ($registered -and [IO.File]::Exists($registered)) { $conflict = $true }
                } finally { $base.Dispose() }
            }
        }
        if ($conflict) { return 'Check path' }
        return 'File only'
    }
    for ($i=0; $i -lt $count; $i++) {
        $packaged = $reader.ReadBoolean()
        $id = $reader.ReadString()
        $result = 'Unchecked'
        try {
            if ($packaged) {
                if ($null -eq $packages) {
                    $module = [Environment]::SystemDirectory + '\WindowsPowerShell\v1.0\Modules\Appx\Appx.psd1'
                    Import-Module -Name $module -ErrorAction Stop
                    $packages = @{}
                    foreach ($pkg in (Appx\Get-AppxPackage)) { $packages[$pkg.PackageFamilyName] = $pkg }
                }
                $family, $appId = $id.Split('!')
                if ($packages.ContainsKey($family)) {
                    $pkg = $packages[$family]
                    $manifest = Appx\Get-AppxPackageManifest -Package $pkg.PackageFullName
                    if ($manifest.Package.Applications.Application.Id -contains $appId -and [IO.Directory]::Exists($pkg.InstallLocation)) {
                        $result = 'Confirmed'
                    }
                }
            } else {
                $result = Test-RegisteredApp $id
            }
        } catch { $result = 'Unchecked' }
        $writer.Write([string]$result)
    }
    $writer.Flush()
} finally { $channel.Dispose() }
