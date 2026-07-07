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
    public void BuildTaskArguments_includes_minimized_flag()
    {
        var args = StartupTaskArguments.Build(@"C:\FanTuner\FanTuner.Presentation.exe", true);
        Assert.Contains("--minimized", args);
        Assert.Contains("FanTuner.Presentation.exe", args);
    }
}
