using FanTuner.Application.Runtime;
using System.Diagnostics;
using System.Reflection;

namespace FanTuner.Presentation.Services;

public sealed class StartupRegistrationService
{
    private const string TaskName = "FanTuner";

    public bool IsRegistered()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = "schtasks",
                Arguments = $"/Query /TN \"{TaskName}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });

            return process?.WaitForExit(3000) == true && process.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    public bool TryRegister(string executablePath, bool startMinimized = false)
    {
        Unregister();

        var arguments = StartupTaskArguments.Build(executablePath, startMinimized);
        var args = $"/Create /TN \"{TaskName}\" /TR {arguments} /SC ONLOGON /RL HIGHEST /F";
        return RunSchTasks(args);
    }

    public bool Unregister()
    {
        if (!IsRegistered())
            return true;

        return RunSchTasks($"/Delete /TN \"{TaskName}\" /F");
    }

    public bool TrySync(bool enabled, string executablePath, bool startMinimized = false)
    {
        if (enabled)
            return TryRegister(executablePath, startMinimized);

        return Unregister();
    }

    private static bool RunSchTasks(string arguments)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = "schtasks",
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });

            return process?.WaitForExit(5000) == true && process.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    public static string GetExecutablePath()
        => Environment.ProcessPath
           ?? Assembly.GetExecutingAssembly().Location
           ?? AppContext.BaseDirectory;
}
