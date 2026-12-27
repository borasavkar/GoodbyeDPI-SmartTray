using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;

namespace GoodbyeDPI.SmartTray;

internal static class Program
{
    private const string PipeName = "GoodbyeDPI_SmartTray_InstancePipe";
    private const string MutexName = "Local\\GoodbyeDPI_SmartTray_SingleInstance";

    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        // 1. Zaten çalışan bir örnek varsa ona sinyal gönder ve çık
        if (TryNotifyRunningInstance())
        {
            return;
        }

        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exePath))
            return;

        // 2. Yönetici yetkisi kontrolü (Görev Zamanlayıcı kaydı varsa UAC sormadan başlat)
        if (!UacTaskScheduler.IsAdministrator())
        {
            if (UacTaskScheduler.IsTaskRegisteredForCurrentExe(exePath, out _) &&
                UacTaskScheduler.TryRunScheduledTask())
            {
                return;
            }

            if (!UacTaskScheduler.RelaunchAsAdminWithUac(exePath))
            {
                MessageBox.Show(
                    "WinDivert paket sürücüsünün yönetilebilmesi için Yönetici izni gereklidir.",
                    "GoodbyeDPI SmartTray",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            return;
        }

        // 3. Tek örnek kilidi
        using var mutex = CreateUserAccessibleMutex(out bool createdNew);
        if (!createdNew)
        {
            TryNotifyRunningInstance();
            return;
        }

        // 4. Beklenmedik uygulama hatalarında otomatik temizlik garantisi
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            SmartCleanEngine.ExecuteCleanup(flushDns: true);
            MessageBox.Show($"Beklenmedik hata oluştu ve temizlik yapıldı:\n{e.Exception.Message}",
                "GoodbyeDPI SmartTray", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, _) =>
        {
            SmartCleanEngine.ExecuteCleanup(flushDns: true);
        };

        var settings = AppSettings.Load();
        using var context = new TrayApplicationContext(settings);
        using var cts = new CancellationTokenSource();

        _ = ListenForSecondInstanceAsync(context, cts.Token);

        Application.Run(context);
        cts.Cancel();
    }

    private static Mutex CreateUserAccessibleMutex(out bool createdNew)
    {
        try
        {
            var security = new MutexSecurity();
            var userSid = WindowsIdentity.GetCurrent().User;
            if (userSid is not null)
            {
                security.AddAccessRule(new MutexAccessRule(
                    userSid,
                    MutexRights.FullControl,
                    AccessControlType.Allow));
            }
            return MutexAcl.Create(false, MutexName, out createdNew, security);
        }
        catch
        {
            return new Mutex(false, MutexName, out createdNew);
        }
    }

    private static bool TryNotifyRunningInstance()
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(150);
            client.WriteByte(1);
            client.Flush();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static async Task ListenForSecondInstanceAsync(TrayApplicationContext context, CancellationToken token)
    {
        var userSid = WindowsIdentity.GetCurrent().User;

        while (!token.IsCancellationRequested)
        {
            try
            {
                NamedPipeServerStream server;
                if (userSid is not null)
                {
                    var pipeSecurity = new PipeSecurity();
                    pipeSecurity.AddAccessRule(new PipeAccessRule(
                        userSid,
                        PipeAccessRights.ReadWrite,
                        AccessControlType.Allow));

                    server = NamedPipeServerStreamAcl.Create(
                        PipeName,
                        PipeDirection.In,
                        1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous,
                        inBufferSize: 16,
                        outBufferSize: 16,
                        pipeSecurity);
                }
                else
                {
                    server = new NamedPipeServerStream(
                        PipeName,
                        PipeDirection.In,
                        1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous);
                }

                await using (server)
                {
                    await server.WaitForConnectionAsync(token);
                    _ = server.ReadByte();
                    context.NotifyAlreadyRunning();
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                try { await Task.Delay(500, token); } catch { break; }
            }
        }
    }
}
