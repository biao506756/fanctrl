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
    MaxAll,
    Fixed,
    CustomSensor
}
