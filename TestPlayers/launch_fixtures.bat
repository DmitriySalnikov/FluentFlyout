@echo off
REM Launches all fixture players (no build, no state checks).
REM Single source of truth for launch args; called by build_and_run.bat and run_tests.bat.
REM Exes are located by name under bin\Release, so any TargetFramework folder works.
REM AudioFan x2: same AUMID, second instance plays another track set (two
REM sessions, one id). StreamBox x2: PWA pattern, one exe under two ids with
REM different tracks. BrandCoreHost/BrandCoreMusic: brand-substring collision -
REM host lives in a whole "BrandCore" path segment, the decoy only holds the
REM brand inside "BrandCoreMusic"; host stays unregistered on purpose and is
REM paused (session, no audio) so the playing decoy can't win on audio - the
REM whole-segment tie-break is the only thing that saves the host's id.
setlocal
cd /d "%~dp0"

call :launch "AuroraMusic" "AuroraMusic.exe"
call :launch "BeatBox" "BeatBox.exe"
call :launch "NightFMPlayer" "NightFMPlayer.exe"
call :launch "WaveTube" "WaveTube.exe"
call :launch "SoundWaveStudio" "SoundWaveStudio.exe"
call :launch "AudioFan" "AudioFan.exe"
call :launch "AudioFan" "AudioFan.exe" --set 2
call :launch "AudioFanPro" "AudioFanPro.exe"
call :launch "StreamBox" "StreamBox.exe" StreamBox.Online
call :launch "StreamBox" "StreamBox.exe" StreamBox.Live --set 2
call :launch "BrandCoreHost" "BrandCoreHost.exe" --paused
call :launch "BrandCoreMusic" "BrandCoreMusic.exe"
REM PwaWave pair: browser-host tie-break for extension ids. The host is a
REM browser-name process (firefox), paused (session, no active audio) under a
REM vendor._crx_ id; the same-brand decoy plays, so without the tie-break it
REM wins the id on audio alone. Both exit on their own (--exit-after), so no
REM stop_all entry is needed for the browser-name process.
call :launch "PwaWaveBrowser" "firefox.exe" --paused --exit-after 300
call :launch "PwaWaveRadio" "PwaWaveRadio.exe" --exit-after 300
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