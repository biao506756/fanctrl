namespace FanTuner.HAL;

public static class FanSpeedValidator
{
    /// <summary>
    /// Nuvoton 等芯片在无 tach 信号时常返回 0 或 30 等占位值。
    /// </summary>
    public static bool IsPlausible(float rpm, byte dutyPercent = 0)
        => Classify(rpm, dutyPercent, isGpu: false) == Abstractions.FanTachQuality.Valid;

    public static Abstractions.FanTachQuality Classify(float? rpm, byte dutyPercent, bool isGpu = false)
    {
        if (rpm is null)
            return Abstractions.FanTachQuality.Unavailable;

        if (rpm <= 0)
        {
            return isGpu || dutyPercent == 0
                ? Abstractions.FanTachQuality.Stopped
                : Abstractions.FanTachQuality.Unavailable;
        }

        if (rpm <= 30)
            return Abstractions.FanTachQuality.Implausible;

        if (dutyPercent >= 20 && rpm < 200)
            return Abstractions.FanTachQuality.Implausible;

        return Abstractions.FanTachQuality.Valid;
    }
}
