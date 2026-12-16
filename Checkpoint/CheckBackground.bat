@echo off
setlocal
rem Read a JSON request from stdin. Never interpret application paths as commands.
rem Output one line per selected executable. 1 = running, 0 = absent, ? = access denied.
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -NonInteractive -Command ^
  "$ErrorActionPreference='Stop'; $req=ConvertFrom-Json -InputObject ([Console]::In.ReadToEnd());" ^
  "$self=Get-Process -Id $PID; $all=Get-Process | Where-Object { $_.SessionId -eq $self.SessionId -and $_.Id -ne $req.owner };" ^
  "foreach($exe in $req.paths){ $name=[IO.Path]::GetFileNameWithoutExtension($exe); $state='0';" ^
  "foreach($p in $all){ if($p.ProcessName -ne $name){continue}; try{$file=$p.Path}catch{$file=$null};" ^
  "if(!$file){$state='?'}elseif($file -eq $exe){$state='1'; break} }; [Console]::WriteLine($state) }"
exit /b %errorlevel%
