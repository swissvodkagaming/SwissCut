$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$root=(Get-Location).Path
$test=Join-Path $root ("work\install-"+[guid]::NewGuid().ToString("N"))
if(Test-Path -LiteralPath $test){throw "Expected unused test path"}
$setup=Join-Path $root "release\0.3.0-alpha.1\SwissCut-Setup.exe"
$log="$test.log"
$p=Start-Process -WindowStyle Hidden -FilePath $setup -ArgumentList @('/VERIFY=1','/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-','/TASKS=desktopicon',('/DIR="'+$test+'"'),('/LOG="'+$log+'"')) -PassThru -Wait
if($p.ExitCode -ne 0){throw "Setup failed with exit code $($p.ExitCode). Check $log"}
foreach($name in @('SwissCut.exe','LICENSE','NOTICE','Licenses\DotNet.txt','Test shortcuts\Desktop\SwissCut Alpha.lnk','Test shortcuts\Start\SwissCut Alpha.lnk','unins000.exe')){
 if(!(Test-Path -LiteralPath (Join-Path $test $name))){throw "Missing $name"}
}
Write-Output "PASS isolated installer and shortcuts $test"
$cli=Join-Path $test 'SwissCut.Cli.exe'
$capabilities=& $cli schema | ConvertFrom-Json
if($LASTEXITCODE -ne 0 -or $capabilities.effects -notcontains 'Monochrome'){throw "CLI unavailable after install"}
Write-Output "PASS installed automation helper"
$app=Join-Path $test 'SwissCut.exe'
$process=Start-Process -WindowStyle Hidden -FilePath $app -WorkingDirectory $test -PassThru
if(!$process.WaitForInputIdle(20000)){throw "Editor failed to initialize"}
Start-Sleep -Seconds 3
$process.Refresh()
if($process.HasExited){throw "Unexpected app exit $($process.ExitCode)"}
Write-Output "Editor $($process.Id) responding=$($process.Responding) title=$($process.MainWindowTitle)"
if(!$process.Responding -or $process.MainWindowTitle -notlike 'SwissCut*'){throw "Missing SwissCut window"}
if(!$process.CloseMainWindow() -or !$process.WaitForExit(15000)){throw "Test editor did not close normally"}
if($process.ExitCode -ne 0){throw "Editor exit $($process.ExitCode)"}
Write-Output "PASS packaged editor launch and exit"
$uninstaller=Join-Path $test "unins000.exe"
if(!($uninstaller.StartsWith("$root\work\install-"))){throw "Test uninstall path check failed"}
$un=Start-Process -WindowStyle Hidden -FilePath $uninstaller -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART') -PassThru -Wait
if($un.ExitCode -ne 0 -or (Test-Path -LiteralPath $app)){throw "Uninstall failed"}
Write-Output "PASS isolated uninstall"
