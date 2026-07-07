using FanTuner.Domain.Enums;

namespace FanTuner.Domain.ValueObjects;

public sealed record HardwareCapability(
    HardwareMappingTier MappingTier,
    string? MotherboardName,
    string? SuperIoChipName,
    bool CanWriteFanPwm,
    bool CanReadFanRpm,
    bool UsesReflectionForTach,
    bool RequiresAdministrator,
    string Summary);
