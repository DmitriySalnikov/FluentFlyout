@echo off
setlocal EnableDelayedExpansion
cd /d "%~dp0"

REM Fast test run: rebuild Verify only (it contains the resolver under test),
REM make sure the fixtures are running, then run the checks.
REM Fixtures themselves are not rebuilt - use build_and_run.bat after changing MiniPlayer.

echo building Verify ...
dotnet build Verify\Verify.csproj -c Release -p:Platform=x64 -v q --nologo || exit /b 1

dir /b /s "AuroraMusic\bin\Release\AuroraMusic.exe" >nul 2>nul
if errorlevel 1 (
    echo fixtures not built - run build_and_run.bat first
    exit /b 1
)

REM count running fixture families; a partial set gets a clean relaunch
set "N=0"
for %%p in (AuroraMusic BeatBox NightFMPlayer WaveTube SoundWaveStudio AudioFan AudioFanPro StreamBox BrandCoreHost BrandCoreMusic PwaWaveRadio firefox) do (
    tasklist /FI "IMAGENAME eq %%p.exe" /NH 2>nul | find "%%p.exe" >nul && set /a N+=1
)
if not !N! EQU 12 (
    echo fixtures running: !N!/12 - relaunching all
    cmd /c stop_all.bat
    call launch_fixtures.bat
) else (
    echo fixtures running: !N!/12
)

set "VERIFY_EXE="
for /f "delims=" %%f in ('dir /b /s "Verify\bin\x64\Release\Verify.exe" 2^>nul') do set "VERIFY_EXE=%%f"
if not defined VERIFY_EXE (
    echo Verify not built
    exit /b 1
)
echo.
"%VERIFY_EXE%" 20
set "RC=%ERRORLEVEL%"
echo.
if "%RC%"=="0" (echo RESULT: ALL PASS) else (echo RESULT: VERIFY FAILED, rc=%RC%)
echo Run stop_all.bat when done.
exit /b %RC%