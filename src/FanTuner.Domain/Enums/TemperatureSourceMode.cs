namespace FanTuner.Domain.Enums;

public enum TemperatureSourceMode
{
    CpuCcdAverage,
    CpuPackage,
    GpuCore,
    GpuHotspot,
    Motherboard,
    Chipset,
    Vrm,
    MaxCpuGpu,
    /// <summary>Highest valid temperature among all sensors.</summary>
    MaxAll,
    /// <summary>Lowest valid temperature among all sensors.</summary>
    MinAll,
    /// <summary>Average of all valid temperature sensors.</summary>
    AverageAll,
    Fixed,
    /// <summary>Single sensor identified by <c>FanChannelPolicy.CustomSensorId</c>.</summary>
    CustomSensor
}
