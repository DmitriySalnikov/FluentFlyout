// Fake media player for FluentFlyout resolver tests: registers a real SMTC session
// (WinRT MediaPlayer + MediaPlaybackList) under a controlled AUMID.
// Per-track SMTC properties: title, artist and a numbered icon as thumbnail.
// Keys: space=pause, 1-3=track, q=quit. SMTC commands (play/pause/skip) are
// answered by the media engine, like FluentFlyout's own buttons do.
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using Windows.Media;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage.Streams;

internal static class Program
{
    private const int TrackCount = 3;

    private static string _aumid = FixtureInfo.Aumid;
    private static int _track = 1;
    private static int _set = 1; // track set: 2 -> "Track 4-6", for second-instance scenarios
    private static bool _silent;
    private static bool _paused; // session exists, no active audio (paused state)
    private static int _exitAfter; // seconds; 0 = never
    private static MediaPlayer? _player;

    // MSDN says user32, current builds export it from shell32; try both
    private const string SetAumidName = "SetCurrentProcessExplicitAppUserModelID";

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = SetAumidName)]
    private static extern int SetAumidUser32(string appID);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = SetAumidName)]
    private static extern int SetAumidShell32(string appID);

    [DllImport("kernel32.dll")]
    private static extern bool FreeConsole();

    private static void SetAumid(string appID)
    {
        try { SetAumidUser32(appID); }
        catch (EntryPointNotFoundException) { SetAumidShell32(appID); }
    }

    [STAThread]
    private static void Main(string[] args)
    {
        bool headless = args.Contains("--headless");
        for (int i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg == "--headless") FreeConsole();
            else if (arg == "--silent") _silent = true;
            else if (arg == "--hidden") { } // handled after AUMID is set
            else if (arg == "--set" && i + 1 < args.Length && int.TryParse(args[++i], out int set)) _set = set;
            else if (arg == "--paused") _paused = true;
            else if (arg == "--exit-after" && i + 1 < args.Length && int.TryParse(args[++i], out int sec)) _exitAfter = sec;
            else if (!arg.StartsWith("--")) _aumid = arg;
        }

        SetAumid(_aumid);

        if (args.Contains("--hidden")) CreateHiddenWindow();

        // WPF Application provides the CoreDispatcher the media engine's
        // completion callbacks need; a bare STA console thread has none
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

        if (_exitAfter > 0)
        {
            var exitTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(_exitAfter) };
            exitTimer.Tick += (_, _) => app.Shutdown();
            exitTimer.Start();
        }

        if (!_silent)
        {
            _player = new MediaPlayer { Volume = 0.01 };
            _player.IsLoopingEnabled = true;
            _player.MediaFailed += (_, _) => Console.WriteLine("[fixture] MediaFailed");
            PlayTrack(_track);
            // paused keeps the SMTC session but no active audio session
            if (_paused) _player.Pause();
        }

        if (!headless)
        {
            Console.Title = FixtureInfo.Title;
            Console.WriteLine($"fake player: aumid={_aumid}, keys: space=pause, 1-3=track, q=quit");
        }

        RunMessageLoop(app, headless);
    }

    // WPF dispatcher pump: processes window messages, COM calls and WinRT
    // completions; console keys are polled by a low-priority timer
    private static void RunMessageLoop(Application app, bool headless)
    {
        if (!headless)
        {
            var timer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(50) };
            timer.Tick += (s, e) =>
            {
                if (!Console.KeyAvailable) return;
                var key = Console.ReadKey(true).Key;
                if (key == ConsoleKey.Q) app.Shutdown();
                else if (key == ConsoleKey.Spacebar && _player != null)
                {
                    if (_player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing) _player.Pause();
                    else _player.Play();
                }
                else if (key is >= ConsoleKey.D1 and <= ConsoleKey.D3)
                {
                    _track = key - ConsoleKey.D0;
                    PlayTrack(_track);
                }
            };
            timer.Start();
        }

        app.Run();
    }

    // WinRT MediaPlayer registers a real SMTC session for this process;
    // the list order starts at the selected track so keys 1-3 switch tracks,
    // and the engine answers SMTC transport commands (skip/play/pause) + loops
    private static void PlayTrack(int track)
    {
        if (_player == null) return;
        var list = new MediaPlaybackList();
        for (int i = 0; i < TrackCount; i++)
            list.Items.Add(CreateItem((track - 1 + i) % TrackCount));
        _player.Source = list;
        _player.Play();
    }

    private static MediaPlaybackItem CreateItem(int trackIndex)
    {
        string path = TrackPath(trackIndex);
        if (!File.Exists(path)) File.WriteAllBytes(path, MakeToneWav(trackIndex));

        var item = new MediaPlaybackItem(MediaSource.CreateFromUri(new Uri(path)));
        var props = item.GetDisplayProperties();
        props.Type = MediaPlaybackType.Music;
        props.MusicProperties.Title = $"Track {trackIndex + 1 + (_set - 1) * TrackCount}";
        props.MusicProperties.Artist = FixtureInfo.Title;
        IRandomAccessStream? thumbnail = LoadThumbnail(trackIndex);
        if (thumbnail != null) props.Thumbnail = RandomAccessStreamReference.CreateFromStream(thumbnail);
        item.ApplyDisplayProperties(props); // commit to the item so SMTC reports it
        return item;
    }

    // numbered track icon next to the exe (copied at build time)
    private static IRandomAccessStream? LoadThumbnail(int trackIndex)
    {
        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, $"track{trackIndex + 1}.png");
            if (!File.Exists(path)) return null;

            var stream = new InMemoryRandomAccessStream();
            var writer = new DataWriter(stream);
            writer.WriteBytes(File.ReadAllBytes(path));
            writer.StoreAsync().AsTask().Wait();
            writer.DetachStream();
            return stream;
        }
        catch
        {
            return null; // thumbnail is optional
        }
    }

    private static string TrackPath(int trackIndex)
    {
        // test hook: point all tracks at a known-good file
        string? overridePath = Environment.GetEnvironmentVariable("FF_TEST_WAV");
        if (!string.IsNullOrEmpty(overridePath)) return overridePath;
        // per-fixture files: fixtures launch at once and must not race on a shared wav
        return Path.Combine(Path.GetTempPath(), $"fake_player_{FixtureInfo.Aumid}_track{trackIndex + 1}.wav");
    }

    // hidden top-level window with the display name, like real background players
    private static void CreateHiddenWindow()
    {
        var wc = new WNDCLASSEXW
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(WindowProc),
            hInstance = Marshal.GetHINSTANCE(typeof(Program).Module),
            lpszClassName = "FluentFlyoutFixtureWindow",
        };
        if (RegisterClassExW(ref wc) == 0) return;

        CreateWindowExW(0, "FluentFlyoutFixtureWindow", FixtureInfo.Title, 0,
            0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, wc.hInstance, IntPtr.Zero);
    }

    private static readonly WindowProcDelegate WindowProc = (_, msg, wParam, lParam) =>
        DefWindowProcW(_, msg, wParam, lParam);

    private delegate IntPtr WindowProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClassExW(ref WNDCLASSEXW lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowExW(int dwExStyle, string lpClassName, string lpWindowName,
        uint dwStyle, int x, int y, int w, int h, IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEXW
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string? lpszClassName;
        public IntPtr hIconSm;
    }

    // 30s tone per track so the switch is audible; quiet to stay harmless
    private static byte[] MakeToneWav(int trackIndex)
    {
        const int rate = 44100;
        const int seconds = 30;
        double freq = 220 * (trackIndex + 1);
        int samples = rate * seconds;
        var pcm = new byte[samples * 2];
        for (int i = 0; i < samples; i++)
        {
            short value = (short)(Math.Sin(2 * Math.PI * freq * i / rate) * 3000);
            pcm[i * 2] = (byte)(value & 0xFF);
            pcm[i * 2 + 1] = (byte)(value >> 8);
        }

        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms, Encoding.UTF8, true);
        w.Write(Encoding.ASCII.GetBytes("RIFF"));
        w.Write(36 + pcm.Length);
        w.Write(Encoding.ASCII.GetBytes("WAVE"));
        w.Write(Encoding.ASCII.GetBytes("fmt "));
        w.Write(16);
        w.Write((short)1);
        w.Write((short)1);
        w.Write(rate);
        w.Write(rate * 2);
        w.Write((short)2);
        w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data"));
        w.Write(pcm.Length);
        w.Write(pcm);
        return ms.ToArray();
    }
}