# Only call after pack.ps1 succeeds. Never use the source checkout as a public remote.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Push-Location (Split-Path $PSScriptRoot)
try {
    $repo = 'neelrajdev/Plyfinch'
    $url = "https://github.com/$repo.git"
    $version = ([xml](Get-Content Checkpoint\Checkpoint.csproj -Raw)).Project.PropertyGroup.Version
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected a stable version' }
    if ((gh repo view $repo --json visibility --jq .visibility) -ne 'PUBLIC') { throw 'Check release repository' }
    $latest = gh release list --repo $repo --limit 100 --exclude-drafts --exclude-pre-releases --json tagName --jq '.[].tagName'
    if ($latest -contains "v$version") { Write-Host "v$version already published"; return }
    foreach ($tag in $latest) {
        if ([version]$tag.TrimStart('v') -gt [version]$version) { throw 'Refusing a release downgrade' }
    }
    $manifest = Get-Content dist\SHA256SUMS.txt
    foreach ($name in 'Plyfinch-Setup.exe','Plyfinch-win-x64.zip') {
        if ($manifest -notcontains ((Get-FileHash -LiteralPath "dist\$name").Hash+'  '+$name)) { throw 'Package hash mismatch' }
    }
    $section = ((Get-Content public\CHANGELOG.md -Raw) -split '(?m)^## ')[1]
    if (!$section -or !$section.StartsWith("$version"+[char]10) -and !$section.StartsWith("$version"+[char]13)) { throw 'Add current version to public/CHANGELOG.md' }
    ($section -split '\r?\n',2)[1].Trim() | Set-Content dist\notes.md -Encoding utf8NoBOM
    $allow = @('README.md','CHANGELOG.md','browser-connections.md','assets/home.png','assets/setup.png','assets/projects.png','assets/plyfinch.png')
    $site = Join-Path $PWD ".test\public-$([guid]::NewGuid().ToString('N'))"
    git -c credential.helper= -c 'credential.helper=!gh auth git-credential' clone $url $site
    if ((git -C $site remote get-url --push origin) -ne $url) { throw 'Unsafe release remote' }
    New-Item -ItemType Directory -Path "$site\assets" -Force | Out-Null
    foreach ($path in $allow) {
        Copy-Item -LiteralPath "public/$path" -Destination "$site/$path" -Force
    }
    git -C $site add -- $allow
    $unexpected = git -C $site diff --cached --name-only | Where-Object { $_ -notin $allow }
    if ($unexpected) { throw 'Unexpected public content' }
    if (git -C $site status --porcelain) {
        git -C $site -c user.name=neelrajdev -c user.email=317959812+neelrajdev@users.noreply.github.com commit -m "Document Plyfinch $version"
        git -C $site -c credential.helper= -c 'credential.helper=!gh auth git-credential' push origin HEAD:main
    }
    gh release create "v$version" dist\Plyfinch-Setup.exe dist\Plyfinch-win-x64.zip dist\SHA256SUMS.txt --repo $repo --target main --latest --title "Plyfinch $version for Windows" --notes-file dist\notes.md
} finally { Pop-Location }
