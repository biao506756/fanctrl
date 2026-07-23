using FanTuner.Domain.Services;

namespace FanTuner.Domain.Tests;

public sealed class FanDutyLimitsTests
{
    [Theory]
    [InlineData(0, 0)]   // intentional stop / zero-RPM must pass through
    [InlineData(5, 10)]
    [InlineData(10, 10)]
    [InlineData(15, 15)]
    [InlineData(100, 100)]
    [InlineData(120, 100)]
    public void Clamp_respects_absolute_bounds(byte input, byte expected)
    {
        Assert.Equal(expected, FanDutyLimits.Clamp(input));
    }

    [Fact]
    public void Clamp_preserves_zero_for_allow_zero_rpm_stop()
    {
        Assert.Equal(0, FanDutyLimits.Clamp(0));
    }

    [Fact]
    public void AbsoluteMinimum_is_below_typical_curve_min_duty()
    {
        // Silent preset uses MinDuty=15; HAL floor must not force 20% anymore.
        Assert.True(FanDutyLimits.AbsoluteMinimum <= 15);
        Assert.Equal(10, FanDutyLimits.AbsoluteMinimum);
    }
}
