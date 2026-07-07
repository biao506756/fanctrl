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

    public string PawnIoHelpUrl => "https://github.com/ioncodes/PawnIO/releases";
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

    public static bool IsPawnIoDriverInstalled(string? driversDirectory = null)
    {
        var root = driversDirectory
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "drivers");

        return File.Exists(Path.Combine(root, "PawnIO.sys"))
            || File.Exists(Path.Combine(root, "PawnIO2.sys"));
    }

    public static bool IsRunningAsAdministrator()
    {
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
