namespace FanTuner.HAL.Profiles;

using FanTuner.Domain.Enums;

/// <summary>
/// Data-driven motherboard fan profile loaded from an external JSON file (nbfc-style).
/// Describes the Super-IO chip and the fan channels exposed by a specific board model,
/// so adding support for a new board only requires dropping a JSON file — no code changes.
/// </summary>
/// <remarks>数据驱动主板映射（叠加于 legacy MotherboardFanProfiles），已由 LhmFanControllerBase 控制循环消费：命中时 BoardProfile 优先，未命中回退 legacy MotherboardFanProfiles。</remarks>
/// <param name="BoardModel">Board model string used for fuzzy lookup, e.g. "MSI MAG B550M MORTAR WIFI (MS-7C94)".</param>
/// <param name="Chip">Super-IO chip family, e.g. "Nuvoton NCT6797D" / "IT8688E".</param>
/// <param name="Channels">Fan channel mapping for this board.</param>
public sealed record BoardProfile(
    string BoardModel,
    string Chip,
    IReadOnlyList<FanChannelMap> Channels);

/// <summary>
/// A single fan channel within a <see cref="BoardProfile"/>.
/// </summary>
/// <param name="Name">Channel label printed on the board, e.g. "CPU_FAN" / "SYS_FAN1".</param>
/// <param name="SensorId">
/// Optional LibreHardwareMonitor sensor identifier this channel should be driven by
/// (e.g. "/amdcpu/0/temperature/0"). Null means follow the CPU temperature source or run at a fixed duty.
/// </param>
/// <param name="MinDuty">Minimum safe duty cycle in percent (0–100).</param>
/// <param name="MaxDuty">Maximum duty cycle in percent (0–100). Must be &gt;= <paramref name="MinDuty"/>.</param>
/// <param name="RpmMultiplier">RPM conversion multiplier applied to the reported tach reading.</param>
/// <param name="PwmIndex">PWM control index the controller writes duty to (matches LHM control order).</param>
/// <param name="TachIndex">Tachometer (fan RPM) index the controller reads speed from.</param>
/// <param name="Role">Functional role of the channel (Cpu/Pump/Chassis/Chipset/Other) used for channel naming and fan-curve selection.</param>
public sealed record FanChannelMap(
    string Name,
    string? SensorId,
    byte MinDuty,
    byte MaxDuty,
    double RpmMultiplier,
    int PwmIndex,
    int TachIndex,
    FanRole Role);
