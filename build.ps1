$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $dotnet = if (Test-Path .\.sdk\dotnet.exe) { '.\.sdk\dotnet.exe' } else { 'dotnet' }
    $zig = if (Test-Path .\.test\compiler\ziglang\zig.exe) { '.\.test\compiler\ziglang\zig.exe' } else { 'zig' }
    New-Item -ItemType Directory -Force -Path .\native\bin | Out-Null
    & $zig cc native\helper.c -target x86_64-windows-gnu -Os -s -municode '-Wl,--subsystem,windows' -lshell32 -luser32 -o native\bin\Plyfinch.Helper.exe
    if ($LASTEXITCODE -ne 0) { throw 'Helper build failed' }
    $stage = Join-Path $PSScriptRoot (".test\package-"+[guid]::NewGuid().ToString("N"))
    $output = Join-Path $stage 'Plyfinch'
    & $dotnet publish .\Checkpoint\Checkpoint.csproj -c Release -o $output --self-contained false -p:DebugType=None
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
    Copy-Item -LiteralPath public\README.md,public\browser-connections.md,docs\Glacier.plyfinch-theme.json -Destination $output
    New-Item -ItemType Directory -Force -Path .\dist | Out-Null
    Copy-Item -LiteralPath $output -Destination .\dist -Recurse -Force
    Compress-Archive -LiteralPath $output -DestinationPath .\dist\Plyfinch-win-x64.zip -Force
} finally {
    Pop-Location
}
