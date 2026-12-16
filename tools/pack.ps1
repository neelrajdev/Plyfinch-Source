# Requires PowerShell 7, Windows x64, .NET 10, Zig 0.14.1 and Node.
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    $dotnet = if (Test-Path .\.sdk\dotnet.exe) { (Resolve-Path .\.sdk\dotnet.exe).Path } else { (Get-Command dotnet.exe).Source }
    & $dotnet run --project tests -c Release -- ci
    if ($LASTEXITCODE) { throw 'Regression tests failed' }
    node tests/browsers.cjs
    if ($LASTEXITCODE) { throw 'Browser tests failed' }
    & .\build.ps1
    & .\installer\build.ps1
    $version = ([xml](Get-Content Checkpoint\Checkpoint.csproj -Raw)).Project.PropertyGroup.Version
    $zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path dist\Plyfinch-win-x64.zip))
    try {
        $files = $zip.Entries.FullName.Replace('\','/')
        foreach ($file in 'Plyfinch.dll','Plyfinch.exe','Plyfinch.Helper.exe','README.md','Chrome/worker.js','Firefox/worker.js') {
            if ($files -notcontains "Plyfinch/$file") { throw "Missing $file" }
        }
        if ($files -match '\.(cs|csproj|sln|xaml|pdb|bin|pfx|key|pem|log|env)$|(^|/)\.(git|test)') { throw 'Unexpected private file in portable package' }
    } finally { $zip.Dispose() }
    foreach ($file in 'dist\Plyfinch-Setup.exe','dist\Plyfinch\Plyfinch.dll') {
        if ((Get-Item -LiteralPath $file).VersionInfo.ProductVersion.Split('+')[0] -ne $version) { throw "Version mismatch in $file" }
    }
    $checks = foreach ($name in 'Plyfinch-Setup.exe','Plyfinch-win-x64.zip') {
        (Get-FileHash -LiteralPath "dist\$name" -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+$name
    }
    $checks | Set-Content -LiteralPath dist\SHA256SUMS.txt -Encoding utf8NoBOM
} finally { Pop-Location }
