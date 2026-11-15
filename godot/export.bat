@echo off
rem Space Garden: builds the beta's release export and zips it (see "Release build" in README.md).
rem   builds\SpaceGarden\                     the exported game (SpaceGarden.exe, its .NET runtime, README.txt)
rem   builds\SpaceGarden-beta-<version>.zip   that folder zipped, to upload; <version> is project.godot's config/version
rem Needs Godot 4.7.2 .NET (GODOT, as in sg.bat) with its 4.7.2 mono export templates installed, and the .NET SDK.
setlocal EnableExtensions
cd /d "%~dp0"
if "%GODOT%"=="" set "GODOT=C:\Tools\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe"
rem The console exe, so the export's output shows here and the script waits for it.
set "GODOT_CONSOLE=%GODOT:.exe=_console.exe%"
set "TEMPLATES=%APPDATA%\Godot\export_templates\4.7.2.stable.mono"

if not exist "%GODOT_CONSOLE%" (
  echo   Godot not found at %GODOT_CONSOLE% ^(set GODOT to the .NET editor's exe^)
  goto failed
)
if not exist "%TEMPLATES%\windows_release_x86_64.exe" (
  echo   The export templates are missing: %TEMPLATES%
  echo   In the Godot editor: Editor ^> Manage Export Templates ^> Download and Install ^(4.7.2 mono^),
  echo   or install Godot_v4.7.2-stable_mono_export_templates.tpz from godotengine.org's download archive.
  goto failed
)

set "VERSION="
for /f "tokens=2 delims==" %%v in ('findstr /b "config/version=" game\project.godot') do set "VERSION=%%~v"
if "%VERSION%"=="" (
  echo   No config/version in game\project.godot
  goto failed
)
set "OUT=builds\SpaceGarden"
set "ZIP=builds\SpaceGarden-beta-%VERSION%.zip"

echo   Space Garden %VERSION%: building...
dotnet build -v q -nologo || goto failed

echo   Exporting the release ^(Windows Desktop^)...
if exist "%OUT%" rmdir /s /q "%OUT%"
mkdir "%OUT%"
"%GODOT_CONSOLE%" --headless --path game --export-release "Windows Desktop" "../%OUT:\=/%/SpaceGarden.exe" > builds\export.log 2>&1
if errorlevel 1 (
  type builds\export.log
  echo   The export failed ^(the log above, also in builds\export.log^).
  goto failed
)
if not exist "%OUT%\SpaceGarden.exe" (
  type builds\export.log
  echo   The export wrote no SpaceGarden.exe.
  goto failed
)
copy /y ..\docs\beta-readme.txt "%OUT%\README.txt" > nul || goto failed

echo   Zipping...
if exist "%ZIP%" del "%ZIP%"
"%SystemRoot%\System32\tar.exe" -a -c -f "%ZIP%" -C builds SpaceGarden || goto failed

for %%z in ("%ZIP%") do set "SIZE=%%~zz"
set /a "MB=SIZE / 1048576"
echo.
echo   Done: godot\%ZIP% ^(%MB% MB^)
if /i not "%~1"=="nopause" pause
exit /b 0

:failed
if /i not "%~1"=="nopause" pause
exit /b 1
