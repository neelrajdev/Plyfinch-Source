# Interactive Windows smoke test. Uses a fresh folder and the actual standalone setup EXE.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$exe = (Resolve-Path "$PSScriptRoot\..\dist\Plyfinch-Setup.exe").Path
$links = @("$([Environment]::GetFolderPath('Programs'))\Plyfinch.lnk", "$([Environment]::GetFolderPath('DesktopDirectory'))\Plyfinch.lnk")
$installer = New-Object -ComObject WindowsInstaller.Installer
$family = '{7988D121-8123-46C5-8A9B-580443F51092}'
if ((Test-Path -LiteralPath (Join-Path ([Environment]::GetFolderPath('Startup')) 'Plyfinch installed at sign-in.lnk')) -or
    $installer.RelatedProducts($family).Count -or ($links | Where-Object { Test-Path -LiteralPath $_ }) -or
    (Test-Path HKCU:\Software\Plyfinch\Installer) -or (Get-Process Plyfinch,Plyfinch-Setup -ErrorAction SilentlyContinue)) {
    throw 'Use a test account without an existing installation, app process or Plyfinch shortcuts.'
}
$folder = Join-Path ([IO.Path]::GetTempPath()) ("Plyfinch test Δ " + [guid]::NewGuid().ToString('N'))
$destination = Join-Path $folder 'Plyfinch'
$entry = Join-Path $destination 'Plyfinch.exe'
New-Item -ItemType Directory -Path $folder | Out-Null
$setup = Join-Path $folder 'Plyfinch-Setup.exe'
Copy-Item -LiteralPath $exe -Destination $setup

function Find-WizardControl($id) {
    $condition = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty,$id)
    $window.FindFirst([Windows.Automation.TreeScope]::Descendants,$condition)
}
function Invoke-WizardButton($id) {
    (Find-WizardControl $id).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function Set-WizardDirectory($path) {
    (Find-WizardControl 'Location').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($path)
}
function Wait-ForWizardState($condition) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while (!(& $condition)) {
        if ($timer.Elapsed.TotalSeconds -gt 90) { throw "Timed out waiting for $condition" }
        Start-Sleep -Milliseconds 120
    }
}

$process = Start-Process -FilePath $setup -WorkingDirectory $folder -WindowStyle Minimized -PassThru
[void]$process.WaitForInputIdle(15000)
Wait-ForWizardState { $process.Refresh(); $process.MainWindowHandle -ne 0 }
$window = [Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
Wait-ForWizardState { (Find-WizardControl 'Heading').Current.Name -eq 'Install Plyfinch' }
Start-Sleep -Milliseconds 600
Set-WizardDirectory $folder
Invoke-WizardButton 'Primary'
Wait-ForWizardState { (Find-WizardControl 'Alert').Current.Name -like "*isn't empty*" }
'PASS occupied destination rejected'
Set-WizardDirectory $destination
Invoke-WizardButton 'Primary'
Wait-ForWizardState { (Find-WizardControl 'Heading').Current.Name -eq 'Plyfinch is ready' -or (Find-WizardControl 'Alert').Current.Name }
if ((Find-WizardControl 'Alert').Current.Name) { throw (Find-WizardControl 'Alert').Current.Name }
$products = $installer.RelatedProducts($family)
if ($products.Count -ne 1) { throw 'Expected one MSI installation' }
$product = $products.Item(0)
if ($installer.ProductInfo($product,'InstallLocation') -ne "$destination\" -or
    $installer.ProductInfo($product,'ProductName') -ne 'Plyfinch' -or
    $installer.ProductInfo($product,'AssignmentType') -ne '0') { throw 'Unexpected installation location or scope' }
$shell = New-Object -ComObject Shell.Application
foreach ($link in $links) {
    $item = $shell.Namespace((Split-Path $link)).ParseName('Plyfinch.lnk')
    if ($item.ExtendedProperty('System.Link.TargetParsingPath') -ne $entry) { throw "Incorrect shortcut $link" }
}
'PASS per-user installation and both shortcuts'
Invoke-WizardButton 'Primary'
if (!$process.WaitForExit(10000)) { throw 'Setup did not exit' }
Wait-ForWizardState { Get-Process Plyfinch -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $entry -and $_.MainWindowTitle -eq 'Plyfinch' } }
$app = Get-Process Plyfinch | Where-Object { $_.Path -eq $entry }
[void]$app.WaitForInputIdle(10000)
# Allow the initial workspace scan to finish before requesting a normal close.
Start-Sleep -Seconds 3
$app.Refresh()
if (!($app.Modules | Where-Object { $_.FileName -eq "$destination\coreclr.dll" })) { throw 'Bundled runtime not loaded' }
'PASS app launched with private runtime'
if (!$app.CloseMainWindow() -or !$app.WaitForExit(10000)) { throw 'App still open' }
if ($installer.ProductInfo($product,'InstallLocation') -ne "$destination\") { throw 'Unexpected uninstall target' }
$uninstall = Start-Process -FilePath "$env:SystemRoot\System32\msiexec.exe" -ArgumentList "/x $product /qn /norestart" -WindowStyle Hidden -Wait -PassThru
if ($uninstall.ExitCode -or (Test-Path $destination) -or ($links | Where-Object {Test-Path $_}) -or
    $installer.RelatedProducts($family).Count) { throw 'Incomplete removal' }
Remove-Item -LiteralPath $setup
[IO.Directory]::Delete($folder)
'PASS custom folder, MSI registration and shortcut removal'
