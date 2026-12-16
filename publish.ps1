#Requires -Version 7.3
param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Push-Location $PSScriptRoot
try {
    $source = 'neelrajdev/Plyfinch-Source'
    if ((git branch --show-current) -ne 'main' -or (git remote get-url --push origin) -ne "https://github.com/$source.git" -or
        (gh repo view $source --json visibility --jq .visibility) -ne 'PRIVATE') { throw 'Expected private main checkout' }
    $project = Resolve-Path Checkpoint\Checkpoint.csproj
    $xml = Get-Content -LiteralPath $project -Raw
    $prior = ([xml]$xml).Project.PropertyGroup.Version
    if ([version]$Version -lt [version]$prior -or ([version]$Version).ToString() -ne $Version) { throw 'Invalid version or downgrade' }
    $changelog = Get-Content public\CHANGELOG.md -Raw
    if ((($changelog -split '(?m)^## ')[1] -split '\r?\n')[0] -ne $Version) { throw 'Write a public changelog entry for this version first' }
    if ($prior -ne $Version) {
        $xml.Replace("<Version>$prior</Version>","<Version>$Version</Version>") | Set-Content -LiteralPath $project -NoNewline -Encoding utf8NoBOM
    }
    & .\tools\pack.ps1
    # Include tracked edits and explicitly staged new files only.
    git add -u
    if (git ls-files --others --exclude-standard) { throw 'Review and stage new files or ignore them before publishing.' }
    if (git diff --cached --name-only) { git commit -m "Release Plyfinch $Version" }
    git -c credential.helper= -c 'credential.helper=!gh auth git-credential' push -u origin main
    & .\tools\release.ps1
} finally { Pop-Location }
