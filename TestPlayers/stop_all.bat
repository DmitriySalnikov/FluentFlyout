@echo off
REM Stops only TestPlayers fixture processes; never touches other media apps.
for %%p in (AuroraMusic BeatBox NightFMPlayer WaveTube SoundWaveStudio SoundWaveUpdater AudioFan AudioFanPro StreamBox BrandCoreHost BrandCoreMusic) do (
    taskkill /IM %%p.exe /F >nul 2>&1
)
echo fixtures stopped