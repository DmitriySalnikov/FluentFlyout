@echo off
REM Registers fixture AUMIDs in shell:AppsFolder via Start Menu shortcuts
REM with System.AppUserModel.ID set (same mechanism real desktop apps use).
cd /d "%~dp0"
dotnet build RegisterFixtures\RegisterFixtures.csproj -c Release -v q --nologo || exit /b 1
set "REG_EXE="
for /f "delims=" %%f in ('dir /b /s "RegisterFixtures\bin\Release\RegisterFixtures.exe" 2^>nul') do set "REG_EXE=%%f"
"%REG_EXE%" "%~dp0."
echo.
echo Run unregister_fixtures.bat to remove them.