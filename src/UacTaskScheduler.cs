using System.Diagnostics;
using System.Security;
using System.Security.Principal;
using System.Text;

namespace GoodbyeDPI.SmartTray;

/// <summary>
/// UAC onayı sormadan yönetici haklarıyla çalışabilmek için Windows Görev Zamanlayıcı (Task Scheduler) entegrasyonu.
/// </summary>
public static class UacTaskScheduler
{
    public const string TaskName = "GoodbyeDPI-SmartTray";

    public static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    public static bool IsTaskRegisteredForCurrentExe(string exePath, out bool hasLogonTrigger)
    {
        hasLogonTrigger = false;
        var res = RunSchtasks($"/Query /TN \"{TaskName}\" /XML");
        if (res.ExitCode != 0 || string.IsNullOrWhiteSpace(res.StdOut))
            return false;

        string xml = res.StdOut;
        hasLogonTrigger = xml.Contains("<LogonTrigger>", StringComparison.OrdinalIgnoreCase);

        string escapedExe = SecurityElement.Escape(exePath) ?? exePath;
        return xml.Contains($"<Command>{escapedExe}</Command>", StringComparison.OrdinalIgnoreCase)
            && xml.Contains("HighestAvailable", StringComparison.OrdinalIgnoreCase);
    }

    public static bool TryRunScheduledTask()
    {
        var res = RunSchtasks($"/Run /TN \"{TaskName}\"");
        return res.ExitCode == 0;
    }

    public static bool RegisterOrUpdateTask(string exePath, bool startAtLogon, out string? errorMessage)
    {
        errorMessage = null;
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            string userSid = identity.User?.Value
                ?? throw new InvalidOperationException("Kullanıcı SID bilgisi alınamadı.");

            string workDir = Path.GetDirectoryName(exePath) ?? AppContext.BaseDirectory;
            string escapedSid = SecurityElement.Escape(userSid)!;
            string escapedExe = SecurityElement.Escape(exePath)!;
            string escapedDir = SecurityElement.Escape(workDir)!;

            string triggersBlock = startAtLogon
                ? $"""
                  <Triggers>
                    <LogonTrigger>
                      <Enabled>true</Enabled>
                      <UserId>{escapedSid}</UserId>
                      <Delay>PT3S</Delay>
                    </LogonTrigger>
                  </Triggers>
                  """
                : "<Triggers />";

            // Not: Priority=5 (Normal öncelik) özellikle ayarlanır; varsayılan 7 (BelowNormal) paket gecikmesi yaratabilir.
            string xml = $"""
                <?xml version="1.0" encoding="UTF-16"?>
                <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
                  <RegistrationInfo>
                    <Description>GoodbyeDPI SmartTray Görev Zamanlayıcı Başlatıcısı</Description>
                  </RegistrationInfo>
                  {triggersBlock}
                  <Principals>
                    <Principal id="Author">
                      <UserId>{escapedSid}</UserId>
                      <LogonType>InteractiveToken</LogonType>
                      <RunLevel>HighestAvailable</RunLevel>
                    </Principal>
                  </Principals>
                  <Settings>
                    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                    <AllowHardTerminate>true</AllowHardTerminate>
                    <StartWhenAvailable>false</StartWhenAvailable>
                    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                    <IdleSettings>
                      <StopOnIdleEnd>false</StopOnIdleEnd>
                      <RestartOnIdle>false</RestartOnIdle>
                    </IdleSettings>
                    <AllowStartOnDemand>true</AllowStartOnDemand>
                    <Enabled>true</Enabled>
                    <Hidden>false</Hidden>
                    <RunOnlyIfIdle>false</RunOnlyIfIdle>
                    <WakeToRun>false</WakeToRun>
                    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                    <Priority>5</Priority>
                  </Settings>
                  <Actions Context="Author">
                    <Exec>
                      <Command>{escapedExe}</Command>
                      <WorkingDirectory>{escapedDir}</WorkingDirectory>
                    </Exec>
                  </Actions>
                </Task>
                """;

            string tempXmlPath = Path.Combine(Path.GetTempPath(), $"gdpi_task_{Guid.NewGuid():N}.xml");
            try
            {
                File.WriteAllText(tempXmlPath, xml, Encoding.Unicode);
                var res = RunSchtasks($"/Create /TN \"{TaskName}\" /XML \"{tempXmlPath}\" /F");
                if (res.ExitCode != 0)
                {
                    errorMessage = string.IsNullOrWhiteSpace(res.StdErr) ? res.StdOut.Trim() : res.StdErr.Trim();
                    return false;
                }
                return true;
            }
            finally
            {
                try { if (File.Exists(tempXmlPath)) File.Delete(tempXmlPath); } catch { }
            }
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    public static bool UnregisterTask()
    {
        var res = RunSchtasks($"/Delete /TN \"{TaskName}\" /F");
        return res.ExitCode == 0;
    }

    public static bool RelaunchAsAdminWithUac(string exePath, string arguments = "")
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = arguments,
                WorkingDirectory = Path.GetDirectoryName(exePath) ?? AppContext.BaseDirectory,
                UseShellExecute = true,
                Verb = "runas"
            };
            Process.Start(psi);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static (int ExitCode, string StdOut, string StdErr) RunSchtasks(string arguments)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = arguments,
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var proc = Process.Start(psi);
            if (proc is null)
                return (-1, string.Empty, "schtasks başlatılamadı.");

            string stdout = proc.StandardOutput.ReadToEnd();
            string stderr = proc.StandardError.ReadToEnd();
            proc.WaitForExit(5000);
            return (proc.ExitCode, stdout, stderr);
        }
        catch (Exception ex)
        {
            return (-1, string.Empty, ex.Message);
        }
    }
}
