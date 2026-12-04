using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace PhoneBox.Agent;

/// <summary>
/// PhoneBox Camera: a camera of Windows 11's own (a "software virtual camera", MFCreateVirtualCamera), so every app
/// lists the phone, the Windows Camera app and Settings included, not only the DirectShow apps that see OBS Virtual
/// Camera. Its media source is a small native DLL (native/PhoneBoxCamera) that Windows' camera service loads; the
/// agent carries it and installs it once with a Windows prompt (it has to live in Program Files and be registered for
/// the whole computer). After that the agent registers the camera for the signed-in user while it runs, and hands it
/// the phone's pictures through shared memory (see PhoneBoxFrames.h for the layout).
/// </summary>
internal static class WindowsCamera
{
    internal const string Clsid = "{4F669B74-2797-4C76-92F4-EEF28596B8F4}";
    internal const string FriendlyName = "PhoneBox Camera";
    internal const string FramesName = @"Global\PhoneBoxCameraFrames";
    internal const int HeaderBytes = 64;
    internal const int Magic = 0x31434250; // "PBC1"
    private const string Resource = "PhoneBoxCamera.dll";

    /// <summary>Software virtual cameras came with Windows 11 (build 22000).</summary>
    public static bool Supported => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);

    private static readonly Lazy<string?> EmbeddedHash = new(() => Embedded() is { } b ? Hash(b) : null);

    /// <summary>The DLL this agent carries (null when it was built without it).</summary>
    internal static byte[]? Embedded()
    {
        using var s = typeof(WindowsCamera).Assembly.GetManifestResourceStream(Resource);
        if (s is null) return null;
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    internal static string Hash(byte[] b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();

    /// <summary>The registered DLL, if it is there.</summary>
    internal static string? InstalledPath()
    {
        try
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var k = hklm.OpenSubKey($@"Software\Classes\CLSID\{Clsid}\InprocServer32");
            return k?.GetValue(null) is string p && File.Exists(p) ? p : null;
        }
        catch { return null; }
    }

    private static string? InstalledHash()
    {
        try { return InstalledPath() is { } p ? Hash(File.ReadAllBytes(p)) : null; }
        catch { return null; }
    }

    /// <summary>After an installation, update or removal.</summary>
    internal static event Action? Changed;

    /// <summary>For the settings page.</summary>
    public static object Status(string outputState) => new
    {
        supported = Supported,
        carried = EmbeddedHash.Value is not null,
        installed = InstalledPath() is not null,
        current = EmbeddedHash.Value is { } h && h == InstalledHash(),
        running = outputState == "windows",
        name = FriendlyName,
    };

    /// <summary>
    /// Installs (or updates, or with <paramref name="remove"/> removes) PhoneBox Camera for the whole computer: one
    /// Windows prompt, then PowerShell as administrator copies the DLL into Program Files and registers it. Each build
    /// gets its own file name, so an update never has to replace a DLL the camera service still has loaded. Returns
    /// null, or what went wrong.
    /// </summary>
    public static async Task<string?> InstallAsync(bool remove, ILogger log, CancellationToken ct)
    {
        if (!Supported) return "PhoneBox Camera needs Windows 11";
        string? temp = null;
        string script;
        if (remove)
        {
            script = """
                $dir = Join-Path $env:ProgramFiles 'PhoneBox\Camera'
                Stop-Service FrameServer -Force -ErrorAction SilentlyContinue
                Get-ChildItem $dir -Filter 'PhoneBoxCamera*.dll' -ErrorAction SilentlyContinue | ForEach-Object {
                  Start-Process regsvr32.exe -ArgumentList '/s', '/u', ('"' + $_.FullName + '"') -Wait
                  Remove-Item $_.FullName -ErrorAction SilentlyContinue
                }
                exit 0
                """;
        }
        else
        {
            var dll = Embedded();
            if (dll is null) return "this agent was built without PhoneBox Camera";
            var hash = Hash(dll);
            temp = Path.Combine(Path.GetTempPath(), $"PhoneBoxCamera-{hash[..12]}.dll");
            await File.WriteAllBytesAsync(temp, dll, ct);
            // copied first, then checked where only administrators can write, so the file can't be swapped in between
            script = $$"""
                $ErrorActionPreference = 'Stop'
                $dir = Join-Path $env:ProgramFiles 'PhoneBox\Camera'
                New-Item -ItemType Directory -Force $dir | Out-Null
                $dst = Join-Path $dir 'PhoneBoxCamera-{{hash[..12]}}.dll'
                # the camera service keeps a loaded camera DLL (and its sources) until it stops: stopped here, it
                # loads the new one the next time an app opens a camera
                Stop-Service FrameServer -Force -ErrorAction SilentlyContinue
                Copy-Item -LiteralPath '{{temp.Replace("'", "''")}}' -Destination $dst -Force
                if ((Get-FileHash -Algorithm SHA256 -LiteralPath $dst).Hash -ne '{{hash}}') { Remove-Item $dst; exit 3 }
                $p = Start-Process regsvr32.exe -ArgumentList '/s', ('"' + $dst + '"') -Wait -PassThru
                if ($p.ExitCode -ne 0) { exit 4 }
                Get-ChildItem $dir -Filter 'PhoneBoxCamera*.dll' | Where-Object FullName -ne $dst | Remove-Item -ErrorAction SilentlyContinue
                exit 0
                """;
        }
        try
        {
            var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            using var p = Process.Start(new ProcessStartInfo("powershell.exe",
                $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand {encoded}")
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            });
            if (p is null) return "Windows didn't start the installer";
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromMinutes(3));
            await p.WaitForExitAsync(timeout.Token);
            log.LogInformation("PhoneBox Camera: {What} finished ({Code})", remove ? "removal" : "installation", p.ExitCode);
            Changed?.Invoke(); // the agent registers the camera again, from the new file (or not at all)
            return p.ExitCode switch
            {
                0 => null,
                3 => "the copied file didn't match, nothing was installed",
                4 => "Windows didn't register the camera (regsvr32 failed)",
                var c => $"the installer stopped with code {c}",
            };
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { return "cancelled at the Windows prompt"; }
        catch (OperationCanceledException) { return "the installer took too long"; }
        finally
        {
            if (temp is not null) try { File.Delete(temp); } catch { }
        }
    }
}

/// <summary>
/// Feeds PhoneBox Camera. A thread registers the camera (again within ten seconds after an installation) and, while an
/// app streams from it, writes the phone's latest picture into the camera's shared memory, or the "starting" picture
/// when auto-start is armed and the phone hasn't sent one yet. The camera itself shows a dark "no signal" picture when
/// nothing fresh is there. While the phone sends, its pictures go in whenever the camera's shared memory exists (the
/// camera service holds it while the camera is loaded), so an app gets the live picture from its first frame.
/// </summary>
internal sealed class WindowsCameraOutput : IWebcamOutput
{
    private const int Width = ObsVirtualCamOutput.Width, Height = ObsVirtualCamOutput.Height;

    private readonly ILogger _log;
    private readonly object _lock = new();
    private readonly AutoResetEvent _wake = new(false);
    private readonly Thread? _thread;
    private byte[]? _pending;
    private bool _live, _armed, _disposed;
    private volatile string _state;
    private volatile int _readers = -1;

    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Unicode)]
    private delegate int StartFn(string name);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int StopFn();

    public WindowsCameraOutput(ILogger log)
    {
        _log = log;
        _state = WindowsCamera.Supported ? "absent" : "unsupported";
        if (!WindowsCamera.Supported) return;
        WindowsCamera.Changed += OnChanged;
        _thread = new Thread(Run) { IsBackground = true, Name = "PhoneBox Camera" };
        _thread.SetApartmentState(ApartmentState.MTA); // MFCreateVirtualCamera wants COM, multithreaded
        _thread.Start();
    }

    /// <summary>"windows" (registered: apps list PhoneBox Camera), "absent" (not installed), "unsupported" (before
    /// Windows 11) or "error".</summary>
    public string State => _state;

    public int Readers => _readers;

    public void Push(byte[] jpeg)
    {
        lock (_lock) { if (_disposed) return; _pending = jpeg; _live = true; }
        _wake.Set();
    }

    public void Stop()
    {
        lock (_lock) { _live = false; _pending = null; }
        _wake.Set();
    }

    public void Arm(bool on)
    {
        lock (_lock) _armed = on;
    }

    private volatile bool _reload;

    private void OnChanged() { _reload = true; _wake.Set(); }

    private void Run()
    {
        IntPtr library = IntPtr.Zero, mapping = IntPtr.Zero, view = IntPtr.Zero;
        StopFn? stop = null;
        var nv12 = new byte[Width * Height * 3 / 2];
        byte[]? idle = null;
        var clock = Stopwatch.StartNew();
        long lastStart = -60_000, lastOpen = -10_000, lastIdle = -10_000, quietSince = 0;
        string? failed = null;
        try
        {
            _ = CoInitializeEx(IntPtr.Zero, 0); // COINIT_MULTITHREADED; the thread lives as long as the agent
            while (true)
            {
                byte[]? jpeg;
                bool live, armed;
                lock (_lock)
                {
                    if (_disposed) return;
                    live = _live;
                    armed = _armed;
                    jpeg = _pending;
                    _pending = null;
                }
                var now = clock.ElapsedMilliseconds;
                if (_reload)
                {
                    // installed, updated or removed: let go of the old registration and DLL, then register again
                    _reload = false;
                    Close(ref mapping, ref view);
                    if (stop is not null) { try { stop(); } catch { } stop = null; }
                    if (library != IntPtr.Zero) { NativeLibrary.Free(library); library = IntPtr.Zero; }
                    _readers = 0;
                    lastStart = now - 60_000;
                }

                if (stop is null && now - lastStart >= 10_000)
                {
                    lastStart = now;
                    if (WindowsCamera.InstalledPath() is { } path)
                    {
                        try
                        {
                            library = NativeLibrary.Load(path);
                            var start = Marshal.GetDelegateForFunctionPointer<StartFn>(NativeLibrary.GetExport(library, "PhoneBoxCamera_Start"));
                            var hr = start(WindowsCamera.FriendlyName);
                            if (hr < 0) throw new COMException("PhoneBoxCamera_Start", hr);
                            stop = Marshal.GetDelegateForFunctionPointer<StopFn>(NativeLibrary.GetExport(library, "PhoneBoxCamera_Stop"));
                            _state = "windows";
                            _readers = 0;
                            failed = null;
                            _log.LogInformation("PhoneBox Camera: apps can pick it now ({Path})", path);
                        }
                        catch (Exception ex)
                        {
                            _state = "error";
                            var why = $"{ex.GetType().Name}: {ex.Message}";
                            if (why != failed) _log.LogWarning("PhoneBox Camera: couldn't register it ({Why})", why);
                            failed = why;
                            if (library != IntPtr.Zero) { NativeLibrary.Free(library); library = IntPtr.Zero; }
                        }
                    }
                    else _state = "absent";
                }

                if (stop is not null)
                {
                    // the camera service creates the shared memory when an app starts streaming
                    if (view == IntPtr.Zero && now - lastOpen >= 250)
                    {
                        lastOpen = now;
                        mapping = OpenFileMappingW(FileMapRead | FileMapWrite, false, WindowsCamera.FramesName);
                        if (mapping != IntPtr.Zero)
                        {
                            view = MapViewOfFile(mapping, FileMapRead | FileMapWrite, 0, 0, (UIntPtr)(uint)(WindowsCamera.HeaderBytes + nv12.Length));
                            if (view == IntPtr.Zero || Marshal.ReadInt32(view) != WindowsCamera.Magic) Close(ref mapping, ref view);
                            else quietSince = now;
                        }
                    }
                    var readers = view == IntPtr.Zero ? 0 : Watching(view);
                    _readers = readers;
                    if (view != IntPtr.Zero)
                    {
                        if (readers > 0 || live) quietSince = now;
                        if (live && jpeg is not null && ObsVirtualCamOutput.Decode(jpeg, nv12)) Write(view, nv12);
                        else if (readers > 0 && !live && armed && now - lastIdle >= 500)
                        {
                            Write(view, idle ??= ObsVirtualCamOutput.IdlePicture());
                            lastIdle = now;
                        }
                        // nobody watches: let go, so the memory goes away with the camera service's source and a
                        // stale reader count can't outlive it
                        else if (readers == 0 && now - quietSince > 5000) Close(ref mapping, ref view);
                    }
                }
                // quick while waiting for an app to open the camera, so its first pictures are already the phone's
                _wake.WaitOne(_readers > 0 ? 33 : stop is not null && view == IntPtr.Zero ? 250 : 500);
            }
        }
        catch (Exception ex)
        {
            _state = "error";
            _log.LogWarning("PhoneBox Camera: stopped feeding it ({Type}: {Message})", ex.GetType().Name, ex.Message);
        }
        finally
        {
            Close(ref mapping, ref view);
            try { stop?.Invoke(); } catch { }
            _readers = -1;
        }
    }

    /// <summary>Whether an app watches: the camera stamps the time of every picture an app asks for (offset 40); a
    /// camera DLL from before that stamp only has its count of running streams (offset 32).</summary>
    private static int Watching(IntPtr view)
    {
        var count = Math.Max(0, Marshal.ReadInt32(view, 32));
        var requestedAt = Marshal.ReadInt64(view, 40);
        if (requestedAt == 0) return count;
        return Environment.TickCount64 - requestedAt < 1500 ? Math.Max(1, count) : 0;
    }

    /// <summary>The seqlock: odd while writing, the time of the finished picture, even again.</summary>
    private static void Write(IntPtr view, byte[] nv12)
    {
        var seq = Marshal.ReadInt64(view, 16);
        if ((seq & 1) == 0) seq++;
        Marshal.WriteInt64(view, 16, seq);
        Thread.MemoryBarrier();
        Marshal.Copy(nv12, 0, view + WindowsCamera.HeaderBytes, nv12.Length);
        Marshal.WriteInt64(view, 24, Environment.TickCount64); // GetTickCount64, the camera service's clock too
        Thread.MemoryBarrier();
        Marshal.WriteInt64(view, 16, seq + 1);
    }

    private static void Close(ref IntPtr mapping, ref IntPtr view)
    {
        if (view != IntPtr.Zero) { UnmapViewOfFile(view); view = IntPtr.Zero; }
        if (mapping != IntPtr.Zero) { CloseHandle(mapping); mapping = IntPtr.Zero; }
    }

    public void Dispose()
    {
        WindowsCamera.Changed -= OnChanged;
        lock (_lock) _disposed = true;
        _wake.Set();
        _thread?.Join(2000);
    }

    private const uint FileMapWrite = 0x0002, FileMapRead = 0x0004;

    [DllImport("ole32.dll")]
    private static extern int CoInitializeEx(IntPtr reserved, uint coInit);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenFileMappingW(uint access, bool inherit, string name);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr MapViewOfFile(IntPtr mapping, uint access, uint offsetHigh, uint offsetLow, UIntPtr bytes);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool UnmapViewOfFile(IntPtr view);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);
}
