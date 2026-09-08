using Microsoft.Win32;

namespace FanTuner.Application.Runtime;

public sealed class RuntimeEnvironmentStatus
{
    public bool IsAdministrator { get; init; }
    public bool IsPawnIoInstalled { get; init; }
    public required string ConfigDirectory { get; init; }
    public required string LogDirectory { get; init; }

    public string AdminDisplay => IsAdministrator ? "已获取（推荐）" : "未获取 — 风扇控制可能失败";

    public string PawnIoDisplay => IsPawnIoInstalled
        ? "已检测到 PawnIO 驱动"
        : "未检测到 — 请从 GitHub 安装 PawnIO 后重启";

    public string PawnIoHelpUrl => "https://github.com/namazso/PawnIO.Setup/releases/latest";
}

public static class RuntimeEnvironmentChecker
{
    public static RuntimeEnvironmentStatus Check()
    {
        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "FanTuner");

        return new RuntimeEnvironmentStatus
        {
            IsAdministrator = IsRunningAsAdministrator(),
            IsPawnIoInstalled = IsPawnIoDriverInstalled(),
            ConfigDirectory = appData,
            LogDirectory = Path.Combine(appData, "logs")
        };
    }

    public static bool IsPawnIoDriverInstalled(
        string? driversDirectory = null,
        string? registeredDriverPath = null)
    {
        var root = driversDirectory
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "drivers");

        if (File.Exists(Path.Combine(root, "PawnIO.sys"))
            || File.Exists(Path.Combine(root, "PawnIO2.sys")))
        {
            return true;
        }

        if (registeredDriverPath is null && driversDirectory is null)
        {
            registeredDriverPath = ReadPawnIoServiceImagePath();
        }

        var resolvedDriverPath = ResolveDriverPath(registeredDriverPath);
        if (resolvedDriverPath is null)
        {
            return false;
        }

        var fileName = Path.GetFileName(resolvedDriverPath);
        return (fileName.Equals("PawnIO.sys", StringComparison.OrdinalIgnoreCase)
                || fileName.Equals("PawnIO2.sys", StringComparison.OrdinalIgnoreCase))
            && File.Exists(resolvedDriverPath);
    }

    private static string? ReadPawnIoServiceImagePath()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO");
            return key?.GetValue("ImagePath") as string;
        }
        catch
        {
            return null;
        }
    }

    private static string? ResolveDriverPath(string? driverPath)
    {
        if (string.IsNullOrWhiteSpace(driverPath))
        {
            return null;
        }

        var path = Environment.ExpandEnvironmentVariables(driverPath.Trim().Trim('"'));
        const string systemRootPrefix = @"\SystemRoot\";
        if (path.StartsWith(systemRootPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                path[systemRootPrefix.Length..]);
        }

        return path;
    }

    public static bool IsRunningAsAdministrator()
    {
        if (!OperatingSystem.IsWindows())
            return false;

        try
        {
            using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            var principal = new System.Security.Principal.WindowsPrincipal(identity);
            return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }
}
