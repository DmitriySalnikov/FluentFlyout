# TestPlayers

Fake media players for testing FluentFlyout's media player name resolution
(`MediaPlayerData`) and SMTC transport control. Each fixture registers a
**real SMTC session** (WinRT `MediaPlayer` + `MediaPlaybackList`) under a
controlled AppUserModelID, plays 30s looping tracks with per-track SMTC
properties (title, artist, numbered icon as thumbnail), and has its own exe
name, icon and display name.

## Usage

- `build_and_run.bat` — generates icons (ImageMagick), builds everything,
  launches all players and runs `Verify` against them.
- `stop_all.bat` — stops fixture processes (only by their own exe names).
- `register_fixtures.bat` — registers fixture AUMIDs in `shell:AppsFolder`
  (Start Menu shortcuts with `System.AppUserModel.ID` set, like real desktop
  apps do). The shortcut display name gets a ` (registered)` suffix, so the
  AppsFolder data is distinguishable from the unregistered state. Without
  registration the resolver exercises the fallback process-scan path; with it,
  the AppsFolder path. `unregister_fixtures.bat` removes them again. The shell
  indexes new shortcuts with a short delay, so the AppsFolder path may need a
  few seconds after registering.
- Each player console: **space** = pause, **1-3** = track, **q** = quit.
  SMTC commands (play/pause/skip from FluentFlyout's buttons or media keys)
  are answered by the media engine.
- Player args: `<aumid>` overrides the baked-in AUMID, `--set N` shifts track
  titles (set 2 = "Track 4-6") so two instances differ visibly, `--headless` =
  no console window, `--hidden` = hidden window with the display name instead,
  `--silent` = no audio/SMTC session (decoy), `--paused` = session without
  active audio, `--exit-after N` = quit after N seconds (self-cleaning
  fixtures).

## Layout

Each exe is built into a subfolder named after its AUMID, like real installs
(`...\net10.0-windows10.0.22000.0\Aurora.AuroraMusic\AuroraMusic.exe`).

## Icons (ImageMagick)

`build_and_run.bat` generates all icons on the fly with ImageMagick
(`magick` must be on PATH - `winget install ImageMagick.ImageMagick`):
per-fixture app icons and the numbered track thumbnails (1-3) that go to
SMTC as per-track covers. They land in `TestPlayers/icons/` (gitignored).
The csproj files reference the icons conditionally, so custom icons placed
there are used as-is. Without ImageMagick the bat warns and builds without
icons - fixtures and `Verify` still work, only the visuals are missing.

## Fixtures and what each one covers

| Exe | AUMID | Scenario |
|---|---|---|
| `AuroraMusic` | `Aurora.AuroraMusic` | Baseline: one windowed process, one session; also the control-test target. |
| `BeatBox` | `BeatBox.Player` | Exact-name baseline with the process name as the first AUMID segment. |
| `NightFMPlayer` | `NightFM.Radio` | AUMID segments don't match the exe name: resolution must fall back to **path/name segment matching**. |
| `WaveTube` | `WaveTube._crx_mnoipkjhgfdsaqwertyuiop1234567` | Browser-extension-style AUMID with a long noise suffix: the **min segment length** filter must ignore the noise. |
| `SoundWaveStudio` | `SoundWave.Studio` | AUMID name spans two path segments of the exe (`SoundWave` + `Studio` inside `SoundWaveStudio`) without an exact match: must win on **matched segment count**. |
| `AudioFan` (x2) | `AudioFan.Music` | Similar-name pair, both always playing: `AudioFan.Music` must win on **exact name match** over the longer `AudioFanPro`. Second instance (`--set 2`) plays another track set under the **same AUMID**: two sessions, one id — the manager's dictionary keeps only one. |
| `AudioFanPro` | `AudioFanPro.Music` | Similar-name competitor: `AudioFanPro.Music` must win on **exact name match** over `AudioFan`. |
| `StreamBox` (x2) | `StreamBox.Online`, `StreamBox.Live` | PWA pattern (like browser PWAs): one host exe under two ids with different tracks; both resolve to the host's display name `StreamBox Browser`. |
| `BrandCoreHost` | `BrandCore._crx_fixture01` | Brand-substring collision, unregistered on purpose: the host exe lives under a whole `BrandCore` path segment, so it must win over the decoy whose path only holds the brand inside `BrandCoreMusic`. Launched paused (session, no active audio) while the decoy plays, so the whole-segment tie-break is the only thing that saves the id. |
| `BrandCoreMusic` | `BrandCoreMusic.Player` | Decoy holding the host's brand as a substring only; resolves to itself via exact name match. |
| `PwaWaveBrowser` | `PwaWave._crx_fixture01` | Browser-host tie-break: a browser-name process (firefox.exe) paused under an extension-style id; the same-brand decoy plays audio, so without the tie-break it wins on audio alone. Exits on its own (`--exit-after`). |
| `PwaWaveRadio` | `PwaWaveRadio.Player` | Same-brand decoy for the pair above; resolves to itself via exact name match. |

## Verify

`Verify` waits for the fixtures' SMTC sessions (via the same
`WindowsMediaController.MediaManager` FluentFlyout uses), then:

1. calls `MediaPlayerData.GetAndCacheMediaPlayerData` for each fixture AUMID
   and compares the resolved title with the expected display name;
2. lists raw SMTC sessions and reports same-AUMID duplicates (the manager's
   dictionary collapses them, so a double-launched player would stay invisible);
3. drives the Aurora fixture with the same transport commands FluentFlyout's
   buttons send (`TryTogglePlayPauseAsync`, `TrySkipNext/PreviousAsync`) and
   checks the playback state and the per-track SMTC titles.

Exit code 0 = all pass.

Additional modes: `Verify [wait] sessions` dumps every live SMTC session
(id, title, artist, status), `Verify [wait] resolve <aumid>...` resolves
arbitrary AUMIDs through the current `MediaPlayerData` - useful for
diagnosing real sessions (browser PWAs, installed players).

## Limitations

- Packaged AppX AUMIDs (`PackageFamilyName!AppId`) can't be registered this
  way - they require an installed MSIX. Everything else can.
- SMTC sessions come from WinRT `MediaPlayer` (Microsoft.Windows.CsWinRT);
  if the media stack is unavailable the player runs silent and Verify
  reports the missing sessions.