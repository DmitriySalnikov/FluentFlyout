@echo off
REM Removes the fixture shortcuts (and their AUMIDs) from shell:AppsFolder.
set "DIR=%APPDATA%\Microsoft\Windows\Start Menu\Programs\FluentFlyout TestPlayers"
if exist "%DIR%" rmdir /s /q "%DIR%"
echo unregistered