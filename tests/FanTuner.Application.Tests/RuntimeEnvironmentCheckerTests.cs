using FanTuner.Application.Runtime;

namespace FanTuner.Application.Tests;

public sealed class RuntimeEnvironmentCheckerTests
{
    [Fact]
    public void IsPawnIoDriverInstalled_detects_driver_file()
    {
        var temp = Path.Combine(Path.GetTempPath(), "fantuner-pawnio-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        File.WriteAllText(Path.Combine(temp, "PawnIO.sys"), string.Empty);

        try
        {
            Assert.True(RuntimeEnvironmentChecker.IsPawnIoDriverInstalled(temp));
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void IsPawnIoDriverInstalled_detects_registered_driver_store_file()
    {
        var temp = Path.Combine(Path.GetTempPath(), "fantuner-pawnio-service-test-" + Guid.NewGuid().ToString("N"));
        var drivers = Path.Combine(temp, "legacy-drivers");
        var driverStore = Path.Combine(temp, "DriverStore");
        var registeredDriver = Path.Combine(driverStore, "PawnIO.sys");
        Directory.CreateDirectory(drivers);
        Directory.CreateDirectory(driverStore);
        File.WriteAllText(registeredDriver, string.Empty);

        try
        {
            Assert.True(RuntimeEnvironmentChecker.IsPawnIoDriverInstalled(drivers, registeredDriver));
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void BuildTaskArguments_includes_minimized_flag()
    {
        var args = StartupTaskArguments.Build(@"C:\FanTuner\FanTuner.Presentation.exe", true);
        Assert.Contains("--minimized", args);
        Assert.Contains("FanTuner.Presentation.exe", args);
    }
}
