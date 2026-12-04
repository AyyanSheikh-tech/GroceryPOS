@echo off
setlocal
title Grocery POS Launcher
cd /d "%~dp0"

set "OUT=%~dp0bin\launcher"
set "DOTNET=dotnet"
set "MSI=%TEMP%\SqlLocalDB.msi"
set "MSIURL=https://download.microsoft.com/download/3/8/d/38de7036-2433-4207-8eae-06e247e17b25/SqlLocalDB.msi"

if not exist "GroceryPOS.csproj" goto no_project

rem ---- 1. .NET Framework 4.8 (app runtime) ----
echo [1/5] Checking .NET Framework 4.8...
powershell -NoProfile -Command "$r=(Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -ErrorAction SilentlyContinue).Release; if($r -ge 528040){exit 0}else{exit 1}"
if errorlevel 1 goto no_netfx

rem ---- 2. .NET SDK (to build) ----
echo [2/5] Checking .NET SDK...
call :has_sdk
if not errorlevel 1 goto sdk_ok
where winget >nul 2>&1
if errorlevel 1 goto no_winget
echo       Installing .NET 8 SDK, please wait...
winget install --id Microsoft.DotNet.SDK.8 -e --accept-package-agreements --accept-source-agreements
set "DOTNET=%ProgramFiles%\dotnet\dotnet.exe"
call :has_sdk
if errorlevel 1 goto sdk_failed
:sdk_ok

rem ---- 3. SQL Server LocalDB ----
echo [3/5] Checking SQL Server LocalDB...
call :find_localdb
if defined SQLLOCALDB goto localdb_ok
echo       Downloading LocalDB...
powershell -NoProfile -Command "$ProgressPreference='SilentlyContinue'; [Net.ServicePointManager]::SecurityProtocol='Tls12'; try{Invoke-WebRequest $env:MSIURL -OutFile $env:MSI -UseBasicParsing}catch{Write-Host $_; exit 1}; $s=Get-AuthenticodeSignature $env:MSI; if($s.Status -ne 'Valid' -or $s.SignerCertificate.Subject -notmatch 'Microsoft'){Write-Host 'Signature check failed'; exit 1}"
if errorlevel 1 goto localdb_failed
echo       Installing LocalDB (click YES on the admin popup)...
powershell -NoProfile -Command "try{$a='/i '+[char]34+$env:MSI+[char]34+' IACCEPTSQLLOCALDBLICENSETERMS=YES /qn /norestart'; $p=Start-Process msiexec.exe -ArgumentList $a -Verb RunAs -Wait -PassThru; if($p.ExitCode -eq 0 -or $p.ExitCode -eq 3010){exit 0}; Write-Host ('msiexec code ' + $p.ExitCode); exit 1}catch{Write-Host $_; exit 1}"
if errorlevel 1 goto localdb_failed
call :find_localdb
if not defined SQLLOCALDB goto localdb_failed
:localdb_ok
"%SQLLOCALDB%" info MSSQLLocalDB 2>nul | findstr /i "MSSQLLocalDB" >nul
if errorlevel 1 "%SQLLOCALDB%" create MSSQLLocalDB
"%SQLLOCALDB%" start MSSQLLocalDB
if errorlevel 1 goto instance_failed

rem ---- 4. Build ----
echo [4/5] Building project...
"%DOTNET%" build "GroceryPOS.csproj" -c Release -o "bin\launcher" --nologo
if errorlevel 1 goto build_failed

rem ---- 5. Default connection string (never overwrites an existing one) ----
echo [5/5] Starting Grocery POS...
if exist "%OUT%\connection.txt" goto run
>"%OUT%\connection.txt" echo Server=(localdb)\MSSQLLocalDB;Database=GroceryPOS;Integrated Security=True;Connect Timeout=60;
:run
start "" "%OUT%\GroceryPOS.exe"
exit /b 0

:has_sdk
"%DOTNET%" --list-sdks 2>nul | findstr /r "^[6-9]\. ^[1-9][0-9]\." >nul
exit /b %errorlevel%

:find_localdb
set "SQLLOCALDB="
for /d %%D in ("%ProgramW6432%\Microsoft SQL Server\*") do if exist "%%D\Tools\Binn\SqlLocalDB.exe" set "SQLLOCALDB=%%D\Tools\Binn\SqlLocalDB.exe"
exit /b 0

:no_project
echo ERROR: start.bat must be in the same folder as GroceryPOS.csproj
goto fail
:no_netfx
echo ERROR: Install .NET Framework 4.8: https://dotnet.microsoft.com/download/dotnet-framework/net48
goto fail
:no_winget
echo ERROR: winget not found. Install .NET 8 SDK manually: https://dotnet.microsoft.com/download/dotnet/8.0
goto fail
:sdk_failed
echo ERROR: .NET SDK install failed. Install it manually, then run start.bat again.
goto fail
:localdb_failed
echo ERROR: LocalDB install failed. Install SQL Server Express LocalDB manually, then run again.
goto fail
:instance_failed
echo ERROR: Could not start LocalDB. Restart the PC and run again.
goto fail
:build_failed
echo ERROR: Build failed. See messages above. If the app is already open, close it first.
goto fail
:fail
echo.
pause
exit /b 1
