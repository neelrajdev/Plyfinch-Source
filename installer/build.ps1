# Run from the repository root with PowerShell 7. Only build tools require Internet access.
param([switch]$PackageOnly)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
$oldRoot = $env:DOTNET_ROOT
$oldRoll = $env:DOTNET_ROLL_FORWARD
try {
    $dotnet = if (Test-Path .\.sdk\dotnet.exe) { (Resolve-Path .\.sdk\dotnet.exe).Path } else { (Get-Command dotnet.exe).Source }
    $env:DOTNET_ROOT = Split-Path $dotnet
    $version = ([xml](Get-Content .\Checkpoint\Checkpoint.csproj -Raw)).Project.PropertyGroup.Version
    $work = Join-Path $PSScriptRoot 'obj\package'
    New-Item -ItemType Directory -Force -Path $work,.\dist | Out-Null
    $wix = "$PSScriptRoot\obj\tools\wix.exe"
    if (!(Test-Path $wix)) {
        & $dotnet tool install wix --tool-path (Split-Path $wix) --version 4.0.6
        if ($LASTEXITCODE) { throw 'WiX installation failed' }
    }
    # Use a fresh publish directory to exclude stale files from previous releases.
    $zig = if (Test-Path .\.test\compiler\ziglang\zig.exe) { '.\.test\compiler\ziglang\zig.exe' } else { 'zig' }
    New-Item -ItemType Directory -Force -Path .\native\bin | Out-Null
    & $zig cc native\helper.c -target x86_64-windows-gnu -Os -s -municode '-Wl,--subsystem,windows' -lshell32 -luser32 -o native\bin\Plyfinch.Helper.exe
    if ($LASTEXITCODE) { throw 'Helper build failed' }
    $source = Join-Path $work ([guid]::NewGuid().ToString('N'))
    & $dotnet publish Checkpoint\Checkpoint.csproj -c Release -r win-x64 --self-contained true -o $source -p:DebugType=None
    if ($LASTEXITCODE) { throw 'Self-contained publish failed' }
    Copy-Item -LiteralPath public\README.md,public\browser-connections.md,docs\Glacier.plyfinch-theme.json -Destination $source
    $packages = (Get-Content Checkpoint\obj\project.assets.json -Raw | ConvertFrom-Json -AsHashtable).packageFolders.Keys | Select-Object -First 1
    $runtime = (Get-Content "$source\Plyfinch.runtimeconfig.json" -Raw | ConvertFrom-Json).runtimeOptions.includedFrameworks[0].version
    $core = "$packages\microsoft.netcore.app.runtime.win-x64\$runtime"
    Copy-Item "$core\LICENSE.TXT" "$source\Licenses\DotNet.txt"
    Copy-Item "$core\THIRD-PARTY-NOTICES.TXT" "$source\Licenses\DotNet-Notices.txt"
    Copy-Item "$packages\microsoft.windowsdesktop.app.runtime.win-x64\$runtime\LICENSE" "$source\Licenses\WindowsDesktop.txt"
    foreach ($name in 'Plyfinch.exe','Plyfinch.Helper.exe','coreclr.dll','PresentationFramework.dll','Chrome\manifest.json','Firefox\manifest.json') {
        if (!(Test-Path -LiteralPath "$source\$name")) { throw "Missing $name" }
    }
    function Get-PackageId([string]$key) {
        $hash = [Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes("Plyfinch-win64/$key"))
        return [guid]::new([byte[]]$hash[0..15]).ToString('B').ToUpperInvariant()
    }
    $product = Get-PackageId "version/$version"
    $upgrade = '{7988D121-8123-46C5-8A9B-580443F51092}'
    $components = [Text.StringBuilder]::new()
    $directories = [Text.StringBuilder]::new()
    $dirs = @{ '.'='INSTALLFOLDER' }
    $bytes = 0
    foreach ($folder in @((Get-Item $source)) + @(Get-ChildItem $source -Directory -Recurse | Sort-Object FullName)) {
        $relative = [IO.Path]::GetRelativePath($source,$folder.FullName)
        if ($relative -ne '.') {
            $parent = $dirs[[IO.Path]::GetRelativePath($source,$folder.Parent.FullName)]
            $dirs[$relative] = 'Dir'+$dirs.Count
            $null = $directories.AppendFormat('<DirectoryRef Id="{0}"><Directory Id="{1}" Name="{2}"/></DirectoryRef>', $parent,$dirs[$relative],[Security.SecurityElement]::Escape($folder.Name))
        }
        $dir = $dirs[$relative]
        $null = $components.AppendFormat('<Component Id="C{0}" Directory="{0}" Guid="{1}"><RegistryValue Root="HKCU" Key="Software\Plyfinch\Installer" Name="{1}" Type="integer" Value="1" KeyPath="yes"/><RemoveFolder Id="R{0}" On="uninstall"/>',$dir,(Get-PackageId "files/$relative"))
        foreach ($file in Get-ChildItem $folder.FullName -File) {
            $bytes += $file.Length
            $null = $components.AppendFormat('<File Source="{0}"/>',[Security.SecurityElement]::Escape($file.FullName))
        }
        $null = $components.Append('</Component>')
    }
    "<Wix xmlns='http://wixtoolset.org/schemas/v4/wxs'><Fragment>$directories<ComponentGroup Id='Files'>$components</ComponentGroup></Fragment></Wix>" | Set-Content "$work\Files.wxs"
    $env:DOTNET_ROLL_FORWARD='Major'
    & $wix build -arch x64 -d "AppVersion=$version" -d "UpgradeCode=$upgrade" -d "ProductCode=$product" installer\Package.wxs "$work\Files.wxs" -o "$work\Plyfinch.msi" -intermediateFolder "$work\wix"
    if ($LASTEXITCODE) { throw 'MSI creation failed' }
    $hash = (Get-FileHash "$work\Plyfinch.msi").Hash
    @"
internal static class Payload {
    public const string Version = "$version", Product = "$product", Upgrade = "$upgrade", Sha256 = "$hash";
    public const long Size = $bytes;
}
"@ | Set-Content "$work\Payload.cs"
    # Clean only the fresh, generated staging directory, never the selected install folder.
    if ((Split-Path (Resolve-Path $source).Path) -eq $work -and (Split-Path $source -Leaf) -match '^[0-9a-f]{32}$') {
        Remove-Item -LiteralPath $source -Recurse -Force
    }
    if (!$PackageOnly) {
        & $dotnet build installer\Setup.csproj -c Release -p:Version=$version
        if ($LASTEXITCODE) { throw 'Setup build failed' }
        Copy-Item installer\bin\Release\net48\Plyfinch-Setup.exe dist\Plyfinch-Setup.exe -Force
        Get-Item dist\Plyfinch-Setup.exe | Select-Object FullName,Length
    }
} finally {
    $env:DOTNET_ROOT = $oldRoot
    $env:DOTNET_ROLL_FORWARD = $oldRoll
    Pop-Location
}
