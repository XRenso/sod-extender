@echo off
rem SOD Extender: Steam launch option. Puts the engine files into the game folder when they are missing or old,
rem then starts the game. It never deletes anything. Steam passes the game command line as the arguments.
setlocal EnableExtensions DisableDelayedExpansion
set "SYS=%SystemRoot%\System32"
set "RT=%~dp0Runtime"
set "GAME=%~dp1"
if "%GAME%"=="" goto :eof
set "GAME=%GAME:~0,-1%"
set "OURS=%GAME%\BepInEx\plugins\SodExtender"
if not exist "%GAME%\Shadows of Doubt.exe" goto run
if not exist "%RT%\sodextender-engine.txt" goto run
if not exist "%GAME%\winhttp.dll" goto install
if not exist "%GAME%\dotnet\coreclr.dll" goto install
"%SYS%\fc.exe" /b "%RT%\sodextender-engine.txt" "%OURS%\sodextender-engine.txt" >nul 2>&1
if not errorlevel 1 goto run

:install
echo SOD Extender: preparing the game folder. The first start takes 1-2 minutes longer.
set "KEEP="
if exist "%GAME%\doorstop_config.ini" set "KEEP=doorstop_config.ini"
if exist "%GAME%\BepInEx\config\BepInEx.cfg" set "KEEP=%KEEP% BepInEx.cfg"
rem A BepInEx that is not ours stays as it is: only our plugin folder is added.
if not exist "%GAME%\BepInEx\core\BepInEx.Core.dll" goto full
if exist "%OURS%\SodExtender.Loader.dll" goto full
"%SYS%\robocopy.exe" "%RT%\BepInEx\plugins\SodExtender" "%OURS%" /E /R:2 /W:1 /NFL /NDL /NJH /NJS /NP >nul
goto copied
:full
"%SYS%\robocopy.exe" "%RT%" "%GAME%" /E /R:2 /W:1 /XF sodextender-engine.txt %KEEP% /NFL /NDL /NJH /NJS /NP >nul
:copied
if errorlevel 8 goto failed
rem The marker goes last: an interrupted copy repeats at the next start.
copy /y "%RT%\sodextender-engine.txt" "%OURS%\sodextender-engine.txt" >nul
goto run

:failed
echo.
echo SOD Extender could not copy its files to:
echo   "%GAME%"
echo Close the game and check that you can write to this folder. The game starts now without the update.
"%SYS%\timeout.exe" /t 15

:run
start "" %*
