// Registers fixture AUMIDs in shell:AppsFolder by creating Start Menu shortcuts
// with the System.AppUserModel.ID property set - the same mechanism real
// non-packaged apps (e.g. Telegram) use. Pass the TestPlayers root directory.
using System.Runtime.InteropServices;

internal static class Program
{
    private static readonly (string Project, string Aumid, string Arguments)[] Fixtures =
    [
        ("AuroraMusic", "Aurora.AuroraMusic", ""),
        ("BeatBox", "BeatBox.Player", ""),
        ("NightFMPlayer", "NightFM.Radio", ""),
        ("WaveTube", "WaveTube._crx_mnoipkjhgfdsaqwertyuiop1234567", ""),
        ("SoundWaveStudio", "SoundWave.Studio", ""),
        ("SoundWaveUpdater", "SoundWave.Updater", ""),
        ("AudioFan", "AudioFan.Music", ""),
        ("AudioFanPro", "AudioFanPro.Music", ""),
        // PWA pattern: one host exe, two ids; the shortcut passes the id as an arg
        ("StreamBox", "StreamBox.Online", ""),
        ("StreamBox", "StreamBox.Live", "StreamBox.Live"),
    ];

    private const string ShortcutFolderName = "FluentFlyout TestPlayers";

    // PKEY_AppUserModel_ID = System.AppUserModel.ID
    private static readonly Guid AppUserModelIdKey = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");

    [STAThread]
    private static int Main(string[] args)
    {
        string root = Path.GetFullPath(args.Length > 0 ? args[0] : Directory.GetParent(AppContext.BaseDirectory)!.Parent!.Parent!.Parent!.FullName);
        string shortcuts = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Programs), ShortcutFolderName);
        Directory.CreateDirectory(shortcuts);

        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        int ok = 0;
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (project, aumid, arguments) in Fixtures)
        {
            // one exe may serve several ids (PWA pattern), so resolve it by
            // searching bin\Release for the exe name instead of deriving the
            // folder from the id or hardcoding the target framework
            string releaseDir = Path.Combine(root, project, "bin", "Release");
            string? exe = Directory.Exists(releaseDir)
                ? Directory.EnumerateFiles(releaseDir, $"{project}.exe", SearchOption.AllDirectories).FirstOrDefault()
                : null;
            if (exe == null)
            {
                Console.WriteLine($"SKIP  {project}: {project}.exe not found under bin\\Release (build first)");
                continue;
            }

            // suffix marks the shortcut as a registered fixture in shell:AppsFolder;
            // two ids may share one exe (PWA pattern), then fall back to an id-based name
            string lnkName = $"{project} (registered)";
            if (!usedNames.Add(lnkName)) lnkName = $"{aumid} (registered)";
            string lnk = Path.Combine(shortcuts, lnkName + ".lnk");
            // the property store write fails on an overwritten .lnk, so start fresh
            if (File.Exists(lnk)) File.Delete(lnk);
            dynamic link = shell.CreateShortcut(lnk);
            link.TargetPath = exe;
            link.WorkingDirectory = Path.GetDirectoryName(exe);
            if (arguments.Length > 0) link.Arguments = arguments;
            link.Save();

            SetShortcutAumid(lnk, aumid);
            Console.WriteLine($"OK    {aumid} -> {exe}");
            ok++;
        }

        Console.WriteLine($"{ok}/{Fixtures.Length} registered in shell:AppsFolder as \"{ShortcutFolderName}\"");
        return ok == Fixtures.Length ? 0 : 1;
    }

    private static void SetShortcutAumid(string lnkPath, string aumid)
    {
        Guid iid = typeof(IPropertyStore).GUID;
        int hr = SHGetPropertyStoreFromParsingName(lnkPath, IntPtr.Zero, 0x2 /* GPS_READWRITE */,
            ref iid, out IntPtr store);
        if (hr != 0) throw ComFailure(hr);

        var storeInterface = (IPropertyStore)Marshal.GetTypedObjectForIUnknown(store, typeof(IPropertyStore));
        Marshal.Release(store);

        var key = new PropertyKey { fmtid = AppUserModelIdKey, pid = 5 };
        IntPtr bstr = SysAllocString(aumid);
        try
        {
            var value = new PropVariant { vt = 8 /* VT_BSTR */, pbnVal = bstr };
            int result = storeInterface.SetValue(ref key, ref value);
            if (result != 0) throw ComFailure(result);
            result = storeInterface.Commit();
            if (result != 0) throw ComFailure(result);
        }
        finally
        {
            SysFreeString(bstr);
        }
    }

    private static Exception ComFailure(int hr) =>
        new COMException($"property store operation failed, hr=0x{hr:X8}", hr);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetPropertyStoreFromParsingName(string pszPath, IntPtr pbc,
        int flags, ref Guid iid, out IntPtr store);

    [DllImport("oleaut32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SysAllocString(string psz);

    [DllImport("oleaut32.dll")]
    private static extern uint SysFreeString(IntPtr bstr);

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid fmtid;
        public uint pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropVariant
    {
        public ushort vt;
        public ushort wReserved1;
        public ushort wReserved2;
        public ushort wReserved3;
        public IntPtr pbnVal; // VT_BSTR payload
    }

    [ComImport]
    [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig]
        int GetCount(out int count);

        [PreserveSig]
        int GetAt(int iProperty, out PropertyKey key);

        [PreserveSig]
        int GetValue(ref PropertyKey key, out PropVariant value);

        [PreserveSig]
        int SetValue(ref PropertyKey key, ref PropVariant value);

        [PreserveSig]
        int Commit();
    }
}