using System.Diagnostics;
using Microsoft.Win32;

namespace GoodbyeDPI.SmartTray;

public sealed class SmartCleanResult
{
    public int StoppedProcessCount { get; init; }
    public List<string> CleanedServices { get; init; } = [];
    public bool DnsFlushed { get; init; }
}

/// <summary>
/// Alt süreç yaşam döngüsü ve kapanış temizliği yöneticisi.
/// </summary>
public sealed class SmartCleanEngine : IDisposable
{
    private readonly ChildProcessJob _job = new();
    private readonly object _sync = new();
    private Process? _activeProcess;
    private volatile bool _intentionalStop;
    private bool _disposed;

    public DpiMode CurrentMode { get; private set; } = DpiMode.Off;

    public event Action<DpiMode, string>? ProcessStoppedUnexpectedly;

    public static string ResolveBinaryDirectory()
    {
        string archFolder = Environment.Is64BitOperatingSystem ? "x86_64" : "x86";
        return Path.Combine(AppContext.BaseDirectory, archFolder);
    }

    public static string ResolveBinaryPath()
        => Path.Combine(ResolveBinaryDirectory(), "goodbyedpi.exe");

    public (bool Success, string Message) StartMode(DpiMode mode, AppSettings settings)
    {
        if (mode == DpiMode.Off)
        {
            StopAndClean();
            return (true, "Hizmet durduruldu ve temizlik tamamlandı.");
        }

        string exePath = ResolveBinaryPath();
        string workDir = ResolveBinaryDirectory();
        if (!File.Exists(exePath))
        {
            return (false, $"Çalıştırılabilir dosya bulunamadı:\n{exePath}");
        }

        string args = mode == DpiMode.Aggressive ? settings.AggressiveArgs : settings.NormalArgs;

        lock (_sync)
        {
            StopInternal(flushDns: false);
            _intentionalStop = false;

            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = args,
                WorkingDirectory = workDir,
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            };

            Process? proc;
            try
            {
                proc = Process.Start(psi);
                if (proc is null)
                    return (false, "Alt süreç başlatılamadı.");

                _job.Assign(proc);
                proc.EnableRaisingEvents = true;
                proc.Exited += (_, _) => OnChildExited(proc, mode);
            }
            catch (Exception ex)
            {
                return (false, $"Başlatma hatası: {ex.Message}");
            }

            if (proc.WaitForExit(450))
            {
                int exitCode = proc.ExitCode;
                proc.Dispose();
                ExecuteCleanup(flushDns: false);
                return (false, $"Alt süreç hemen sonlandı (Çıkış kodu: {exitCode}). Yönetici izinlerini kontrol edin.");
            }

            _activeProcess = proc;
            CurrentMode = mode;
        }

        string label = mode == DpiMode.Aggressive ? "Agresif Mod (-9)" : "Normal Mod (-5)";
        return (true, $"{label} çalışıyor.");
    }

    public SmartCleanResult StopAndClean()
    {
        lock (_sync)
        {
            return StopInternal(flushDns: true);
        }
    }

    private SmartCleanResult StopInternal(bool flushDns)
    {
        _intentionalStop = true;

        if (_activeProcess is not null)
        {
            try
            {
                if (!_activeProcess.HasExited)
                {
                    _activeProcess.Kill();
                    _activeProcess.WaitForExit(1500);
                }
            }
            catch
            {
                // Genel temizlik kalan süreçleri kapatır
            }
            finally
            {
                try { _activeProcess.Dispose(); } catch { }
                _activeProcess = null;
            }
        }

        CurrentMode = DpiMode.Off;
        return ExecuteCleanup(flushDns);
    }

    private void OnChildExited(Process exitedProc, DpiMode previousMode)
    {
        bool unexpected = false;

        lock (_sync)
        {
            if (_intentionalStop || !ReferenceEquals(_activeProcess, exitedProc))
                return;

            try { _activeProcess?.Dispose(); } catch { }
            _activeProcess = null;
            CurrentMode = DpiMode.Off;
            unexpected = true;
        }

        if (unexpected)
        {
            ExecuteCleanup(flushDns: true);
            ProcessStoppedUnexpectedly?.Invoke(
                previousMode,
                "Alt süreç beklenmedik şekilde kapandı. Sürücü ve DNS temizliği otomatik yapıldı.");
        }
    }

    public static SmartCleanResult ExecuteCleanup(bool flushDns = true)
    {
        int stoppedCount = 0;

        foreach (var proc in Process.GetProcessesByName("goodbyedpi"))
        {
            using (proc)
            {
                try
                {
                    if (!proc.HasExited)
                    {
                        proc.Kill();
                        proc.WaitForExit(1000);
                        stoppedCount++;
                    }
                }
                catch { }
            }
        }

        var candidateServices = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "WinDivert",
            "WinDivert1.4"
        };

        try
        {
            using var servicesKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services", writable: false);
            if (servicesKey is not null)
            {
                foreach (string subName in servicesKey.GetSubKeyNames())
                {
                    if (subName.StartsWith("WinDivert", StringComparison.OrdinalIgnoreCase))
                    {
                        candidateServices.Add(subName);
                    }
                }
            }
        }
        catch { }

        var cleaned = new List<string>();
        foreach (string name in candidateServices)
        {
            RunCommand("sc.exe", $"stop \"{name}\"");
            if (RunCommand("sc.exe", $"delete \"{name}\"") == 0)
            {
                cleaned.Add(name);
            }
        }

        bool dnsOk = false;
        if (flushDns)
        {
            dnsOk = RunCommand("ipconfig.exe", "/flushdns") == 0;
        }

        return new SmartCleanResult
        {
            StoppedProcessCount = stoppedCount,
            CleanedServices = cleaned,
            DnsFlushed = dnsOk
        };
    }

    private static int RunCommand(string fileName, string arguments)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            using var proc = Process.Start(psi);
            proc?.WaitForExit(3000);
            return proc?.ExitCode ?? -1;
        }
        catch
        {
            return -1;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        StopAndClean();
        _job.Dispose();
    }
}
