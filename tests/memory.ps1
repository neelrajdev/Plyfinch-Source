$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    if(Get-Process -Name Plyfinch,Plyfinch.Helper,Checkpoint,Checkpoint.Helper -ErrorAction SilentlyContinue){throw 'Quit Plyfinch before running the test.'}
    if(!(Test-Path native\bin\Plyfinch.Helper.exe)){throw 'Run build.ps1 first.'}
    $dotnet=if(Test-Path .\.sdk\dotnet.exe){'.\.sdk\dotnet.exe'}else{'dotnet'}
    & $dotnet build tests -c Release
    if($LASTEXITCODE -ne 0){throw 'Test build failed'}
    New-Item -ItemType Directory -Force .test\bench | Out-Null
    Copy-Item tests\bin\Release\net10.0-windows\* .test\bench -Recurse -Force
    # The helper accepts only its sibling Plyfinch.exe, so give the smoke apphost that name.
    Copy-Item .test\bench\Smoke.exe .test\bench\Plyfinch.exe -Force
    if(!(Test-Path .test\history-v4\library.bin)){
        & .\.test\bench\Plyfinch.exe seed .test\history-v4
        if($LASTEXITCODE -ne 0){throw 'Synthetic data creation failed'}
    }
    & .\.test\bench\Plyfinch.exe check .test\history-v4
    if($LASTEXITCODE -ne 0){throw 'Library check failed'}
    & .\.test\bench\Plyfinch.exe inspect .test\history-v4
    if($LASTEXITCODE -ne 0){throw 'Profile inspection failed'}
    node tests/idle.cjs
    if($LASTEXITCODE -ne 0){throw 'Idle test failed'}
    & .\.test\bench\Plyfinch.exe quit .test\history-v4
    if($LASTEXITCODE -ne 0){throw 'Full exit failed'}
    & .\.test\bench\Plyfinch.exe check .test\history-v4
    if($LASTEXITCODE -ne 0){throw 'Recovery check failed'}
    if(Get-Process -Name Plyfinch,Plyfinch.Helper,Checkpoint,Checkpoint.Helper -ErrorAction SilentlyContinue){throw 'Process still running'}
} finally {
    Pop-Location
}

