namespace FanTuner.Domain.Entities;

using FanTuner.Domain.Enums;

public sealed class Fan
{
    public int Index { get; set; }
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string ControllerId { get; set; } = string.Empty;
    public string ChipName { get; set; } = string.Empty;
    public float CurrentSpeed { get; set; }
    public byte CurrentDuty { get; set; }
    public byte LastAppliedDuty { get; set; }
    public bool IsControllable { get; set; } = true;
    public bool IsGpu { get; set; }
    public bool IsPump { get; set; }
    public FanRole Role { get; set; } = FanRole.Other;
    public string TachQuality { get; set; } = "Unavailable";
}
