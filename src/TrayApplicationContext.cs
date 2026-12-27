using System.Diagnostics;
using System.Reflection;
using Microsoft.Win32;

namespace GoodbyeDPI.SmartTray;

public sealed class TrayApplicationContext : ApplicationContext
{
    private readonly AppSettings _settings;
    private readonly SmartCleanEngine _engine;
    private readonly NotifyIcon _notifyIcon;
    private readonly SynchronizationContext _uiContext;

    private readonly Icon _iconBlue;
    private readonly Icon _iconRed;
    private readonly Icon _iconGrayForDarkTaskbar;
    private readonly Icon _iconGrayForLightTaskbar;

    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _statusHeaderItem;
    private readonly ToolStripMenuItem _normalModeItem;
    private readonly ToolStripMenuItem _aggressiveModeItem;
    private readonly ToolStripMenuItem _stopCleanItem;
    private readonly ToolStripMenuItem _skipUacItem;
    private readonly ToolStripMenuItem _startWithWindowsItem;
    private readonly ToolStripMenuItem _notificationsItem;

    private readonly ToolStripMenuItem _launchLastUsedItem;
    private readonly ToolStripMenuItem _launchNormalItem;
    private readonly ToolStripMenuItem _launchAggressiveItem;
    private readonly ToolStripMenuItem _launchOffItem;

    public TrayApplicationContext(AppSettings settings)
    {
        _settings = settings;
        _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

        _iconBlue = LoadTrayIcon("shield-blue.ico", SystemIcons.Shield);
        _iconRed = LoadTrayIcon("shield-red.ico", SystemIcons.Warning);
        _iconGrayForDarkTaskbar = LoadTrayIcon("shield-gray.ico", SystemIcons.Application);
        _iconGrayForLightTaskbar = LoadTrayIcon("shield-gray-light.ico", _iconGrayForDarkTaskbar);

        _engine = new SmartCleanEngine();
        _engine.ProcessStoppedUnexpectedly += OnEngineUnexpectedStop;

        var baseFont = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        var boldFont = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold);

        _menu = new ContextMenuStrip
        {
            Renderer = new ModernMenuRenderer(),
            Font = baseFont,
            ShowImageMargin = true,
            BackColor = Color.FromArgb(28, 32, 40),
            ForeColor = Color.FromArgb(240, 244, 248)
        };

        _statusHeaderItem = new ToolStripMenuItem("● Durum: Kapalı (Temiz)")
        {
            Enabled = true,
            Font = boldFont,
            Tag = "header",
            ForeColor = Color.FromArgb(160, 174, 192)
        };
        // Başlığa tıklanınca yanlışlıkla kapanmaması için pasif eylem
        _statusHeaderItem.Click += (_, _) => { };

        _normalModeItem = new ToolStripMenuItem("Normal Mod (-5) Başlat", null, (_, _) => ActivateMode(DpiMode.Normal));
        _aggressiveModeItem = new ToolStripMenuItem("Agresif Mod (-9) Başlat", null, (_, _) => ActivateMode(DpiMode.Aggressive));
        _stopCleanItem = new ToolStripMenuItem("Durdur ve Tam Temizlik (SmartClean)", null, (_, _) => PerformStopAndClean(showToast: true));

        // Başlangıç davranışı alt menüsü
        var launchBehaviorMenu = new ToolStripMenuItem("Uygulama Açıldığında");
        _launchLastUsedItem = new ToolStripMenuItem("Son Kullanılan Modu Başlat", null, (_, _) => SetLaunchBehavior(LaunchBehavior.LastUsed));
        _launchNormalItem = new ToolStripMenuItem("Normal Mod (-5) Başlat", null, (_, _) => SetLaunchBehavior(LaunchBehavior.Normal));
        _launchAggressiveItem = new ToolStripMenuItem("Agresif Mod (-9) Başlat", null, (_, _) => SetLaunchBehavior(LaunchBehavior.Aggressive));
        _launchOffItem = new ToolStripMenuItem("Kapalı (Beklemede) Başlat", null, (_, _) => SetLaunchBehavior(LaunchBehavior.Off));
        launchBehaviorMenu.DropDownItems.AddRange([
            _launchLastUsedItem,
            _launchNormalItem,
            _launchAggressiveItem,
            _launchOffItem
        ]);

        // Ayarlar alt menüsü
        var optionsMenu = new ToolStripMenuItem("Ayarlar");
        _skipUacItem = new ToolStripMenuItem("UAC Onayı Sormadan Çalıştır (Görev Zamanlayıcı)", null, (_, _) => ToggleSkipUac());
        _startWithWindowsItem = new ToolStripMenuItem("Windows Açılışında Otomatik Başlat", null, (_, _) => ToggleStartWithWindows());
        _notificationsItem = new ToolStripMenuItem("Bildirimleri Göster", null, (_, _) => ToggleNotifications());
        var openConfigItem = new ToolStripMenuItem("Parametre Dosyasını Aç (settings.json)", null, (_, _) => OpenSettingsFile());
        var openFolderItem = new ToolStripMenuItem("Uygulama Klasörünü Aç", null, (_, _) => OpenAppFolder());

        optionsMenu.DropDownItems.AddRange([
            _skipUacItem,
            _startWithWindowsItem,
            _notificationsItem,
            new ToolStripSeparator(),
            openConfigItem,
            openFolderItem
        ]);

        var exitItem = new ToolStripMenuItem("Temizle ve Çık", null, (_, _) => CleanAndExit())
        {
            Font = boldFont
        };

        _menu.Items.AddRange([
            _statusHeaderItem,
            new ToolStripSeparator(),
            _normalModeItem,
            _aggressiveModeItem,
            _stopCleanItem,
            new ToolStripSeparator(),
            launchBehaviorMenu,
            optionsMenu,
            new ToolStripSeparator(),
            exitItem
        ]);

        _notifyIcon = new NotifyIcon
        {
            Icon = GetStoppedIcon(),
            Text = "GoodbyeDPI SmartTray - Kapalı",
            ContextMenuStrip = _menu,
            Visible = true
        };
        _notifyIcon.MouseDoubleClick += OnTrayIconDoubleClick;

        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        SystemEvents.SessionEnding += OnSessionEnding;
        Application.ApplicationExit += OnApplicationExit;

        SyncScheduledTaskOnStartup();
        CleanOrphanStateBeforeStart();
        RunInitialLaunchBehavior();
        UpdateUiState();
    }

    public void NotifyAlreadyRunning()
    {
        _uiContext.Post(_ =>
        {
            if (_engine.CurrentMode == DpiMode.Off)
            {
                DpiMode preferred = _settings.LastUsedMode == DpiMode.Off ? DpiMode.Normal : _settings.LastUsedMode;
                ActivateMode(preferred);
                return;
            }

            string activeLabel = _engine.CurrentMode == DpiMode.Aggressive
                ? "Agresif Mod (-9) aktif"
                : "Normal Mod (-5) aktif";
            ShowToast("GoodbyeDPI SmartTray Çalışıyor", $"Sistem tepsisinde açık ({activeLabel}).", ToolTipIcon.Info, force: true);
        }, null);
    }

    private void SyncScheduledTaskOnStartup()
    {
        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exePath))
            return;

        if (_settings.SkipUacWithTaskScheduler || _settings.StartWithWindows)
        {
            bool registered = UacTaskScheduler.IsTaskRegisteredForCurrentExe(exePath, out bool hasLogon);
            if (!registered || hasLogon != _settings.StartWithWindows)
            {
                UacTaskScheduler.RegisterOrUpdateTask(exePath, _settings.StartWithWindows, out _);
            }
        }
    }

    private static void CleanOrphanStateBeforeStart()
    {
        // Önceki bir elektrik kesintisi veya zorla kapanmadan kalan kalıntı sürücü varsa başlangıçta temizle
        SmartCleanEngine.ExecuteCleanup(flushDns: false);
    }

    private void RunInitialLaunchBehavior()
    {
        DpiMode target = _settings.OnAppLaunch switch
        {
            LaunchBehavior.Normal => DpiMode.Normal,
            LaunchBehavior.Aggressive => DpiMode.Aggressive,
            LaunchBehavior.LastUsed => _settings.LastUsedMode == DpiMode.Off ? DpiMode.Normal : _settings.LastUsedMode,
            _ => DpiMode.Off
        };

        if (target != DpiMode.Off)
        {
            ActivateMode(target);
        }
    }

    private void OnTrayIconDoubleClick(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
            return;

        if (_engine.CurrentMode == DpiMode.Off)
        {
            DpiMode preferred = _settings.LastUsedMode == DpiMode.Off ? DpiMode.Normal : _settings.LastUsedMode;
            ActivateMode(preferred);
        }
        else
        {
            PerformStopAndClean(showToast: true);
        }
    }

    private void ActivateMode(DpiMode mode)
    {
        if (_engine.CurrentMode == mode)
            return;

        var (success, message) = _engine.StartMode(mode, _settings);
        if (success)
        {
            _settings.LastUsedMode = mode;
            _settings.Save();
            UpdateUiState();
            ShowToast("GoodbyeDPI Aktif", message, ToolTipIcon.Info);
        }
        else
        {
            UpdateUiState();
            ShowToast("Başlatma Hatası", message, ToolTipIcon.Error, force: true);
        }
    }

    private void PerformStopAndClean(bool showToast)
    {
        var result = _engine.StopAndClean();
        UpdateUiState();

        if (showToast)
        {
            string driverNote = result.CleanedServices.Count > 0
                ? $"Sürücü ({string.Join(", ", result.CleanedServices)}) kaldırıldı ve DNS temizlendi."
                : "Süreç, WinDivert sürücüsü ve DNS önbelleği temizlendi.";
            ShowToast("SmartClean Tamamlandı", driverNote, ToolTipIcon.Info);
        }
    }

    private void OnEngineUnexpectedStop(DpiMode previousMode, string reason)
    {
        _uiContext.Post(_ =>
        {
            UpdateUiState();
            ShowToast("Otomatik SmartClean", reason, ToolTipIcon.Warning, force: true);
        }, null);
    }

    private void SetLaunchBehavior(LaunchBehavior behavior)
    {
        _settings.OnAppLaunch = behavior;
        _settings.Save();
        UpdateUiState();
    }

    private void ToggleSkipUac()
    {
        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exePath))
            return;

        bool newValue = !_settings.SkipUacWithTaskScheduler;
        if (newValue)
        {
            if (UacTaskScheduler.RegisterOrUpdateTask(exePath, _settings.StartWithWindows, out string? err))
            {
                _settings.SkipUacWithTaskScheduler = true;
                _settings.Save();
                ShowToast("UAC-sız Başlatma Aktif", "Görev Zamanlayıcı kaydı oluşturuldu. Artık onay penceresi çıkmayacak.", ToolTipIcon.Info, force: true);
            }
            else
            {
                ShowToast("Görev Oluşturulamadı", err ?? "Bilinmeyen hata", ToolTipIcon.Error, force: true);
            }
        }
        else
        {
            _settings.SkipUacWithTaskScheduler = false;
            _settings.StartWithWindows = false;
            _settings.Save();
            UacTaskScheduler.UnregisterTask();
            ShowToast("UAC-sız Başlatma Kapatıldı", "Görev Zamanlayıcı kaydı silindi.", ToolTipIcon.Info, force: true);
        }

        UpdateUiState();
    }

    private void ToggleStartWithWindows()
    {
        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exePath))
            return;

        bool enable = !_settings.StartWithWindows;
        if (enable)
        {
            if (UacTaskScheduler.RegisterOrUpdateTask(exePath, startAtLogon: true, out string? err))
            {
                _settings.StartWithWindows = true;
                _settings.SkipUacWithTaskScheduler = true;
                _settings.Save();
                ShowToast("Otomatik Başlatma Aktif", "Windows oturumu açıldığında sistem tepsisinde başlayacak.", ToolTipIcon.Info, force: true);
            }
            else
            {
                ShowToast("Ayar Kaydedilemedi", err ?? "Görev Zamanlayıcı hatası", ToolTipIcon.Error, force: true);
            }
        }
        else
        {
            _settings.StartWithWindows = false;
            _settings.Save();
            if (_settings.SkipUacWithTaskScheduler)
                UacTaskScheduler.RegisterOrUpdateTask(exePath, startAtLogon: false, out _);
            else
                UacTaskScheduler.UnregisterTask();
        }

        UpdateUiState();
    }

    private void ToggleNotifications()
    {
        _settings.ShowNotifications = !_settings.ShowNotifications;
        _settings.Save();
        UpdateUiState();
    }

    private void OpenSettingsFile()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "settings.json");
        if (!File.Exists(path))
            _settings.Save();

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            });
        }
        catch { }
    }

    private static void OpenAppFolder()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = AppContext.BaseDirectory,
                UseShellExecute = true
            });
        }
        catch { }
    }

    private void UpdateUiState()
    {
        switch (_engine.CurrentMode)
        {
            case DpiMode.Normal:
                _notifyIcon.Icon = _iconBlue;
                _notifyIcon.Text = "GoodbyeDPI SmartTray - Normal Mod (-5) Aktif";
                _statusHeaderItem.Text = "● Aktif: Normal Mod (-5)";
                _statusHeaderItem.ForeColor = Color.FromArgb(96, 178, 255);
                _normalModeItem.Checked = true;
                _aggressiveModeItem.Checked = false;
                _stopCleanItem.Text = "Durdur ve Tam Temizlik (SmartClean)";
                break;

            case DpiMode.Aggressive:
                _notifyIcon.Icon = _iconRed;
                _notifyIcon.Text = "GoodbyeDPI SmartTray - Agresif Mod (-9) Aktif";
                _statusHeaderItem.Text = "● Aktif: Agresif Mod (-9)";
                _statusHeaderItem.ForeColor = Color.FromArgb(255, 118, 118);
                _normalModeItem.Checked = false;
                _aggressiveModeItem.Checked = true;
                _stopCleanItem.Text = "Durdur ve Tam Temizlik (SmartClean)";
                break;

            default:
                _notifyIcon.Icon = GetStoppedIcon();
                _notifyIcon.Text = "GoodbyeDPI SmartTray - Kapalı (Sürücü Temiz)";
                _statusHeaderItem.Text = "● Durum: Kapalı (Sürücü Temiz)";
                _statusHeaderItem.ForeColor = Color.FromArgb(165, 178, 196);
                _normalModeItem.Checked = false;
                _aggressiveModeItem.Checked = false;
                _stopCleanItem.Text = "Zorla Tam Temizlik Yap (SmartClean)";
                break;
        }

        _launchLastUsedItem.Checked = _settings.OnAppLaunch == LaunchBehavior.LastUsed;
        _launchNormalItem.Checked = _settings.OnAppLaunch == LaunchBehavior.Normal;
        _launchAggressiveItem.Checked = _settings.OnAppLaunch == LaunchBehavior.Aggressive;
        _launchOffItem.Checked = _settings.OnAppLaunch == LaunchBehavior.Off;

        _skipUacItem.Checked = _settings.SkipUacWithTaskScheduler;
        _startWithWindowsItem.Checked = _settings.StartWithWindows;
        _notificationsItem.Checked = _settings.ShowNotifications;
    }

    private void ShowToast(string title, string message, ToolTipIcon icon, bool force = false)
    {
        if (!force && !_settings.ShowNotifications)
            return;

        try
        {
            _notifyIcon.ShowBalloonTip(2500, title, message, icon);
        }
        catch { }
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (_engine.CurrentMode == DpiMode.Off)
        {
            _notifyIcon.Icon = GetStoppedIcon();
        }
    }

    private Icon GetStoppedIcon()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", writable: false);
            if (key?.GetValue("SystemUsesLightTheme") is int light && light == 1)
            {
                return _iconGrayForLightTaskbar;
            }
        }
        catch { }

        return _iconGrayForDarkTaskbar;
    }

    private void OnSessionEnding(object sender, SessionEndingEventArgs e)
    {
        _engine.Dispose();
    }

    private void OnApplicationExit(object? sender, EventArgs e)
    {
        CleanupTrayResources();
    }

    private void CleanAndExit()
    {
        CleanupTrayResources();
        ExitThread();
    }

    private void CleanupTrayResources()
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        SystemEvents.SessionEnding -= OnSessionEnding;
        Application.ApplicationExit -= OnApplicationExit;

        _engine.Dispose();

        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
    }

    private static Icon LoadTrayIcon(string fileName, Icon fallback)
    {
        Size targetSize = SystemInformation.SmallIconSize;

        try
        {
            string diskPath = Path.Combine(AppContext.BaseDirectory, "ico", fileName);
            if (File.Exists(diskPath))
            {
                using var fullIcon = new Icon(diskPath);
                return CreateSharpSizedIcon(fullIcon, targetSize);
            }
        }
        catch { }

        try
        {
            var asm = Assembly.GetExecutingAssembly();
            string resourceName = $"GoodbyeDPI.SmartTray.Icons.{fileName}";
            using var stream = asm.GetManifestResourceStream(resourceName);
            if (stream is not null)
            {
                using var fullIcon = new Icon(stream);
                return CreateSharpSizedIcon(fullIcon, targetSize);
            }
        }
        catch { }

        return fallback;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private static Icon CreateSharpSizedIcon(Icon source, Size size)
    {
        using var srcBmp = source.ToBitmap();
        using var resized = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(resized))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            g.DrawImage(srcBmp, new Rectangle(0, 0, size.Width, size.Height));
        }

        IntPtr hIcon = resized.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }
}
