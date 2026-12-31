@echo off
setlocal EnableDelayedExpansion
cd /d "%~dp0"

REM TestPlayers: build all fixture players + Verify, launch the players, run Verify.
REM Only touches TestPlayers processes; never launches or stops other apps.

if not exist "icons" mkdir "icons"
where magick >nul 2>&1
if errorlevel 1 (
    echo warning: ImageMagick not found, building without icons
) else (
    call :makeicon AuroraMusic      "#E91E63" "A"
    call :makeicon BeatBox          "#3F51B5" "B"
    call :makeicon NightFMPlayer    "#009688" "N"
    call :makeicon WaveTube         "#FF9800" "W"
    call :makeicon SoundWaveStudio  "#9C27B0" "S"
    call :makeicon SoundWaveUpdater "#607D8B" "U"
    call :makeicon AudioFan         "#8BC34A" "F"
    call :makeicon AudioFanPro      "#00BCD4" "P"
    call :makeicon StreamBox        "#795548" "X"
    REM track icons 1-3, sent to SMTC as per-track thumbnails
    magick -size 256x256 xc:"#4CAF50" -gravity center -fill white -pointsize 150 -annotate 0 "1" "icons\track1.png"
    magick -size 256x256 xc:"#2196F3" -gravity center -fill white -pointsize 150 -annotate 0 "2" "icons\track2.png"
    magick -size 256x256 xc:"#FF5722" -gravity center -fill white -pointsize 150 -annotate 0 "3" "icons\track3.png"
)

REM --- build fixtures (AnyCPU) and Verify (x64, references FluentFlyout) ---
for %%p in (AuroraMusic BeatBox NightFMPlayer WaveTube SoundWaveStudio SoundWaveUpdater AudioFan AudioFanPro StreamBox BrandCoreHost BrandCoreMusic) do (
    echo building %%p ...
    dotnet build "%%p\%%p.csproj" -c Release -v q --nologo || exit /b 1
)
echo building Verify ...
dotnet build Verify\Verify.csproj -c Release -p:Platform=x64 -v q --nologo || exit /b 1

REM --- launch fixtures (shared with run_tests.bat) ---
REM each exe lives in a subfolder named after its AUMID, like real installs
call launch_fixtures.bat

REM --- verify resolution and SMTC control (waits up to 20s for sessions) ---
echo.
set "VERIFY_EXE="
for /f "delims=" %%f in ('dir /b /s "Verify\bin\x64\Release\Verify.exe" 2^>nul') do set "VERIFY_EXE=%%f"
"%VERIFY_EXE%" 20
set "RC=%ERRORLEVEL%"
echo.
if "%RC%"=="0" (echo RESULT: ALL PASS) else (echo RESULT: VERIFY FAILED, rc=%RC%)
echo Run stop_all.bat when done.
exit /b %RC%

REM :makeicon name color letter
:makeicon
magick -size 256x256 xc:%~2 -gravity center -fill white -pointsize 150 -annotate 0 "%~3" "icons\%~1.png"
magick "icons\%~1.png" "icons\%~1.ico"
exit /b 0