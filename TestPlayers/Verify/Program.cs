// Verifies FluentFlyout's media player name resolution and SMTC control against
// running TestPlayers fixtures: waits for their SMTC sessions, checks the
// resolved title per AUMID, then drives the player with the same transport
// commands FluentFlyout's buttons send (pause/resume/skip).
// Usage: Verify [waitSeconds]
using System.Windows.Media;
using FluentFlyout.Classes.Utils;
using Windows.Media.Control;
using WindowsMediaController;
using static WindowsMediaController.MediaManager;

internal static class Program
{
    // fixture AUMID -> expected resolved title (FileDescription of the winning process)
    private static readonly (string Aumid, string Expected)[] Fixtures =
    [
        ("Aurora.AuroraMusic", "Aurora Music"),
        ("BeatBox.Player", "BeatBox"),
        ("NightFM.Radio", "Night FM"),
        ("WaveTube._crx_mnoipkjhgfdsaqwertyuiop1234567", "WaveTube"),
        ("SoundWave.Studio", "SoundWave Studio"),
        ("AudioFan.Music", "AudioFan"),
        ("AudioFanPro.Music", "AudioFanPro"),
        ("StreamBox.Online", "StreamBox Browser"),
        ("StreamBox.Live", "StreamBox Browser"),
        ("BrandCore._crx_fixture01", "BrandCore Browser"),
        ("BrandCoreMusic.Player", "BrandCore Music"),
        ("PwaWave._crx_fixture01", "PwaWave Browser"),
        ("PwaWaveRadio.Player", "PwaWave Radio"),
    ];

    [STAThread]
    private static async Task<int> Main(string[] args)
    {
        int waitSeconds = args.Length > 0 && int.TryParse(args[0], out int w) ? w : 20;

        var mediaManager = new MediaManager();
        mediaManager.Start();

        if (args.Length > 1 && args[1] == "probe")
        {
            // detailed control diagnostics against the Aurora fixture
            await ProbeControlAsync(mediaManager);
            return 0;
        }

        if (args.Length > 1 && args[1] == "resolve")
        {
            // resolve an arbitrary AUMID through the current MediaPlayerData
            foreach (var id in args.Skip(2))
            {
                (string title, _) = MediaPlayerData.GetAndCacheMediaPlayerData(id);
                Console.WriteLine($"{id} -> \"{title}\"");
            }
            return 0;
        }

        if (args.Length > 1 && args[1] == "audio")
        {
            // active audio session pids: the resolver's tie-break input, read-only
            var enumerator = new NAudio.CoreAudioApi.MMDeviceEnumerator();
            foreach (var device in enumerator.EnumerateAudioEndPoints(NAudio.CoreAudioApi.DataFlow.Render, NAudio.CoreAudioApi.DeviceState.Active))
            {
                using (device)
                {
                    var sessions = device.AudioSessionManager.Sessions;
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        var session = sessions[i];
                        if (session.State != NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateActive) continue;
                        int pid = (int)session.GetProcessID;
                        string name = "?";
                        try { name = System.Diagnostics.Process.GetProcessById(pid).ProcessName; } catch { }
                        Console.WriteLine($"audio: pid={pid} {name} device={device.ID}");
                    }
                }
            }
            return 0;
        }

        if (args.Length > 1 && args[1] == "sessions")
        {
            // dump every live SMTC session: id, title, artist, status
            foreach (var session in mediaManager.CurrentMediaSessions.Values)
            {
                string title = "?", artist = "?", status = "?";
                try
                {
                    var props = await session.ControlSession.TryGetMediaPropertiesAsync();
                    title = props.Title ?? "?";
                    artist = props.Artist ?? "?";
                }
                catch { }
                try { status = session.ControlSession.GetPlaybackInfo()?.PlaybackStatus.ToString() ?? "?"; } catch { }
                Console.WriteLine($"{session.Id} | {title} | {artist} | {status}");
            }
            return 0;
        }

        // poll until every fixture has an SMTC session or the deadline passes
        var deadline = DateTime.UtcNow.AddSeconds(waitSeconds);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (DateTime.UtcNow < deadline && Fixtures.Any(f => !seen.Contains(f.Aumid)))
        {
            foreach (var session in mediaManager.CurrentMediaSessions.Values)
                seen.Add(session.Id);
            Thread.Sleep(250);
        }

        int failures = 0;
        foreach (var (aumid, expected) in Fixtures)
        {
            if (!seen.Contains(aumid))
            {
                Console.WriteLine($"FAIL  {aumid}: no SMTC session appeared");
                failures++;
                continue;
            }

            (string title, ImageSource? icon) = MediaPlayerData.GetAndCacheMediaPlayerData(aumid);
            bool ok = title == expected;
            Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {aumid} -> \"{title}\" (expected \"{expected}\")");
            if (!ok) failures++;
        }

        // raw session list, unlike the manager's dictionary: same-AUMID duplicates
        // (e.g. two AudioFan instances) are collapsed there and would stay invisible
        try
        {
            var rawManager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var duplicates = rawManager.GetSessions()
                .GroupBy(s => s.SourceAppUserModelId, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .Select(g => $"{g.Key} x{g.Count()}")
                .ToList();
            if (duplicates.Count > 0)
                Console.WriteLine($"note: duplicate sessions (manager keeps one): {string.Join(", ", duplicates)}");
        }
        catch { }

        failures += await RunControlTestsAsync(mediaManager);

        // report sessions that are neither fixtures nor expected, for awareness
        var unexpected = mediaManager.CurrentMediaSessions.Values
            .Where(s => Fixtures.All(f => !string.Equals(f.Aumid, s.Id, StringComparison.OrdinalIgnoreCase)))
            .Select(s => s.Id)
            .ToList();
        if (unexpected.Count > 0)
            Console.WriteLine($"note: {unexpected.Count} other session(s) present: {string.Join(", ", unexpected)}");

        Console.WriteLine(failures == 0 ? "ALL PASS" : $"{failures} failure(s)");
        return failures == 0 ? 0 : 1;
    }

    // prints the state after each control step, for diagnosing SMTC command handling
    private static async Task ProbeControlAsync(MediaManager mediaManager)
    {
        var session = mediaManager.CurrentMediaSessions.Values
            .FirstOrDefault(s => s.Id == "Aurora.AuroraMusic");
        if (session == null) { Console.WriteLine("probe: no Aurora session"); return; }

        var control = session.ControlSession;

        async Task State(string label)
        {
            string status = "null";
            string title = "null";
            try { status = control.GetPlaybackInfo()?.PlaybackStatus.ToString() ?? "null"; }
            catch (Exception e) { status = "err:0x" + e.HResult.ToString("X8"); }
            try { title = (await control.TryGetMediaPropertiesAsync()).Title ?? "null"; }
            catch (Exception e) { title = "err:0x" + e.HResult.ToString("X8"); }
            Console.WriteLine($"{label}: status={status} title={title}");
        }

        await State("initial");
        await Task.Delay(500);
        await control.TryTogglePlayPauseAsync();
        await Task.Delay(1000);
        await State("after toggle 1 (expect Paused)");
        await control.TryTogglePlayPauseAsync();
        await Task.Delay(1000);
        await State("after toggle 2 (expect Playing)");
        await control.TrySkipNextAsync();
        await Task.Delay(1000);
        await State("after skip next (expect Track 2)");
        await control.TrySkipPreviousAsync();
        await Task.Delay(1000);
        await State("after skip prev (expect Track 1)");
    }

    // drives the Aurora fixture with the transport commands FluentFlyout sends
    private static async Task<int> RunControlTestsAsync(MediaManager mediaManager)
    {
        Console.WriteLine();
        var session = mediaManager.CurrentMediaSessions.Values
            .FirstOrDefault(s => s.Id == "Aurora.AuroraMusic");
        if (session == null)
        {
            Console.WriteLine("SKIP  control tests: Aurora session missing");
            return 0;
        }

        var control = session.ControlSession;
        int failures = 0;

        void Report(string name, bool ok)
        {
            Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  control: {name}");
            if (!ok) failures++;
        }

        await control.TryTogglePlayPauseAsync();
        Report("pause -> Paused",
            await WaitUntilAsync(() => control.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused));

        await control.TryTogglePlayPauseAsync();
        Report("resume -> Playing",
            await WaitUntilAsync(() => control.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing));

        Report("initial title -> Track 1",
            await WaitUntilAsync(async () =>
            {
                try { return (await control.TryGetMediaPropertiesAsync()).Title == "Track 1"; }
                catch { return false; }
            }));

        await control.TrySkipNextAsync();
        Report("skip next -> Track 2",
            await WaitUntilAsync(async () =>
            {
                try { return (await control.TryGetMediaPropertiesAsync()).Title == "Track 2"; }
                catch { return false; }
            }));

        await control.TrySkipPreviousAsync();
        Report("skip previous -> Track 1",
            await WaitUntilAsync(async () =>
            {
                try { return (await control.TryGetMediaPropertiesAsync()).Title == "Track 1"; }
                catch { return false; }
            }));

        return failures;
    }

    private static async Task<bool> WaitUntilAsync(Func<bool> condition, int seconds = 5)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < deadline)
        {
            if (condition()) return true;
            await Task.Delay(200);
        }
        return condition();
    }

    private static async Task<bool> WaitUntilAsync(Func<Task<bool>> condition, int seconds = 5)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < deadline)
        {
            if (await condition()) return true;
            await Task.Delay(200);
        }
        return await condition();
    }
}