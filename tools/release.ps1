# Only publish after pack.ps1 succeeds. Both check modes are read-only.
param([switch]$PlanOnly, [switch]$VerifyOnly, [switch]$DocsOnly)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

function Sync-ReleaseDocs {
    $allow = @('README.md','LICENSE','CONTRIBUTING.md','SECURITY.md','CHANGELOG.md','browser-connections.md','assets/home.png','assets/setup.png','assets/projects.png','assets/plyfinch.png',
        'assets/panorama.png','assets/installer.png','assets/portable.png')
    $site = Join-Path $PWD ".test\public-$([guid]::NewGuid().ToString('N'))"
    git -c credential.helper= -c 'credential.helper=!gh auth git-credential' clone $url $site
    if ((git -C $site remote get-url --push origin) -ne $url) { throw 'Unsafe release remote' }
    New-Item -ItemType Directory -Path "$site\assets" -Force | Out-Null
    foreach ($path in $allow) {
        $source = switch ($path) {
            'browser-connections.md' { 'docs/browser-connections.md' }
            { $_ -in 'README.md','LICENSE','SECURITY.md','CONTRIBUTING.md' } { $path }
            default { "public/$path" }
        }
        Copy-Item -LiteralPath $source -Destination "$site/$path" -Force
    }
    git -C $site add -- $allow
    $unexpected = git -C $site diff --cached --name-only | Where-Object { $_ -notin $allow }
    if ($unexpected) { throw 'Unexpected public content' }
    if (git -C $site status --porcelain) {
        git -C $site -c user.name=neelrajdev -c user.email=317959812+neelrajdev@users.noreply.github.com commit -m "Document Plyfinch $version"
        git -C $site -c credential.helper= -c 'credential.helper=!gh auth git-credential' push origin HEAD:main
    }
}

Push-Location (Split-Path $PSScriptRoot)
try {
    $repo = 'neelrajdev/Plyfinch'
    $url = "https://github.com/$repo.git"
    if ($env:GITHUB_ACTIONS -eq 'true') {
        if ($env:GITHUB_REPOSITORY -ne 'neelrajdev/Plyfinch-Source' -or $env:GITHUB_REF -ne 'refs/heads/main' -or
            $env:GITHUB_EVENT_NAME -notin 'push','workflow_dispatch') { throw 'Expected the trusted main branch' }
        if (!$PlanOnly -and !$env:GH_TOKEN) {
            throw 'Missing PLYFINCH_RELEASE_TOKEN. Add it in Plyfinch-Source Actions secrets and rerun this job.'
        }
    }
    $version = ([xml](Get-Content Checkpoint\Checkpoint.csproj -Raw)).Project.PropertyGroup.Version
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected a stable version' }
    if ((gh api "repos/$repo" --jq .visibility) -ne 'public') { throw 'Check release repository' }
    if ($DocsOnly) { Sync-ReleaseDocs; return }
    if ($VerifyOnly) {
        $probe = Join-Path $PWD ".test\probe-$([guid]::NewGuid().ToString('N'))"
        git -c credential.helper= -c 'credential.helper=!gh auth git-credential' clone --depth 1 --branch main --no-checkout $url $probe
        git -C $probe -c credential.helper= -c 'credential.helper=!gh auth git-credential' push --dry-run origin HEAD:refs/heads/main
        Write-Host "Public repository access verified for $repo. No changes made."
        return
    }
    $latest = gh api "repos/$repo/releases?per_page=100" --paginate --jq '.[] | select(.draft == false and .prerelease == false) | .tag_name'
    if ($latest -contains "v$version") { Write-Host "v$version already published"; return }
    foreach ($tag in $latest) {
        if ([version]$tag.TrimStart('v') -gt [version]$version) { throw 'Refusing a release downgrade' }
    }
    if ($PlanOnly) {
        Write-Host "New stable version v$version"
        if ($env:GITHUB_OUTPUT) { 'publish=true' | Add-Content -LiteralPath $env:GITHUB_OUTPUT }
        return
    }
    $manifest = Get-Content dist\SHA256SUMS.txt
    foreach ($name in 'Plyfinch-Setup.exe','Plyfinch-win-x64.zip') {
        if ($manifest -notcontains ((Get-FileHash -LiteralPath "dist\$name").Hash+'  '+$name)) { throw 'Package hash mismatch' }
    }
    $sections = (Get-Content public\CHANGELOG.md -Raw) -split '(?m)^## '
    $section = $sections | Where-Object { ($_ -split '\r?\n',2)[0] -ceq $version } | Select-Object -First 1
    $notes = if ($section) { ($section -split '\r?\n',2)[1].Trim() }
    # Never generate public notes from private commits or pull request titles.
    if (!$notes) { $notes = "Plyfinch $version for Windows x64. Download the standalone installer or the portable ZIP and verify it using SHA256SUMS.txt." }
    $notes | Set-Content dist\notes.md -Encoding utf8NoBOM
    # A small static fallback for clients behind GitHub's anonymous API rate limit.
    $packages = foreach ($name in 'Plyfinch-Setup.exe','Plyfinch-win-x64.zip') {
        $file = Get-Item -LiteralPath "dist\$name"
        @{name=$name; size=$file.Length; digest='sha256:'+(Get-FileHash -LiteralPath $file.FullName).Hash.ToLowerInvariant()}
    }
    @{tag_name="v$version"; body=$notes; draft=$false; prerelease=$false; assets=$packages} |
        ConvertTo-Json -Depth 4 | Set-Content dist\update.json -Encoding utf8NoBOM
    Sync-ReleaseDocs
    gh release create "v$version" dist\Plyfinch-Setup.exe dist\Plyfinch-win-x64.zip dist\SHA256SUMS.txt dist\update.json --repo $repo --target main --latest --title "Plyfinch $version for Windows" --notes-file dist\notes.md
} finally { Pop-Location }
