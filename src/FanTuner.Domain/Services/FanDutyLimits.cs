namespace FanTuner.Domain.Services;

/// <summary>
/// Hardware-level PWM bounds. Application-layer <c>FanCurve.MinDuty</c> is enforced upstream
/// and should stay at or above <see cref="AbsoluteMinimum"/> when spinning.
/// Intentional 0% (zero-RPM / stop) is preserved so <c>AllowZeroRpm</c> can reach the HAL.
/// </summary>
public static class FanDutyLimits
{
    /// <summary>Absolute floor for non-zero PWM at the HAL write boundary (not a curve default).</summary>
    public const byte AbsoluteMinimum = 10;

    public const byte AbsoluteMaximum = 100;

    /// <summary>
    /// Clamps duty for hardware write. <c>0</c> means stop and is left unchanged;
    /// values in <c>1..AbsoluteMinimum-1</c> are raised to <see cref="AbsoluteMinimum"/>.
    /// </summary>
    public static byte Clamp(byte dutyPercent)
    {
        if (dutyPercent == 0)
            return 0;

        return (byte)Math.Clamp(dutyPercent, AbsoluteMinimum, AbsoluteMaximum);
    }
}
