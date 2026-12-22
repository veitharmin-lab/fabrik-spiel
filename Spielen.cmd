@echo off
rem Baut das Projekt und startet das Spiel
cd /d "%~dp0"
"%ProgramFiles%\dotnet\dotnet.exe" build Fabrik.csproj -v q -nologo || (pause & exit /b 1)
set "GODOT="
for /d %%D in ("%LOCALAPPDATA%\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_*") do for /d %%E in ("%%D\Godot_v4.8*") do set "GODOT=%%E\Godot_v4.8-stable_mono_win64.exe"
if not defined GODOT (echo Godot 4.8 .NET nicht gefunden. & pause & exit /b 1)
start "" "%GODOT%" --path . %*
