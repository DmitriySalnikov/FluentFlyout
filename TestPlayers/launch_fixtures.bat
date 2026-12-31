@echo off
REM Launches all fixture players (no build, no state checks).
REM Single source of truth for launch args; called by build_and_run.bat and run_tests.bat.
REM Exes are located by name under bin\Release, so any TargetFramework folder works.
REM BeatBox x2: silent twin (audio tie-breaker). SoundWaveUpdater: invisible sibling
REM (headless + hidden named window, silent). AudioFan x2: same AUMID, second instance
REM plays another track set (two sessions, one id). StreamBox x2: PWA pattern, one exe
REM under two ids with different tracks. BrandCoreHost/BrandCoreMusic: brand-substring
REM collision - host lives in a whole "BrandCore" path segment, the decoy only holds
REM the brand inside "BrandCoreMusic"; host stays unregistered on purpose.
setlocal
cd /d "%~dp0"

call :launch "AuroraMusic" "AuroraMusic.exe"
call :launch "BeatBox" "BeatBox.exe"
call :launch "BeatBox" "BeatBox.exe" --silent
call :launch "NightFMPlayer" "NightFMPlayer.exe"
call :launch "WaveTube" "WaveTube.exe"
call :launch "SoundWaveStudio" "SoundWaveStudio.exe"
call :launch "SoundWaveUpdater" "SoundWaveUpdater.exe" --headless --hidden --silent
call :launch "AudioFan" "AudioFan.exe"
call :launch "AudioFan" "AudioFan.exe" --set 2
call :launch "AudioFanPro" "AudioFanPro.exe"
call :launch "StreamBox" "StreamBox.exe" StreamBox.Online
call :launch "StreamBox" "StreamBox.exe" StreamBox.Live --set 2
call :launch "BrandCoreHost" "BrandCoreHost.exe"
call :launch "BrandCoreMusic" "BrandCoreMusic.exe"
endlocal
exit /b 0

REM :launch <project> <exe> [start args...]
REM finds the exe under the project's bin\Release (any TFM folder) and starts it
:launch
set "FOUND="
for /f "delims=" %%f in ('dir /b /s "%~1\bin\Release\%~2" 2^>nul') do (
    start "" "%%f" %3 %4 %5 %6
    set "FOUND=1"
)
if not defined FOUND echo warning: %~2 not built - run build_and_run.bat
exit /b 0