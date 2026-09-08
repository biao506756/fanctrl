using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL;
using FanTuner.HAL.Profiles;

namespace FanTuner.Application.Policies;

public sealed class HardwareCapabilityEvaluator
{
    public HardwareCapability Evaluate(IHardwareSession hardwareSession)
    {
        var profile = hardwareSession.FanTachService.ActiveProfile;
        var motherboardName = hardwareSession.FanTachService.MotherboardName;
        var hasControllers = hardwareSession.FanControllers.Count > 0;
        var chipName = hardwareSession.FanControllers.FirstOrDefault()?.ChipName;
        var motherboardSnapshots = hardwareSession.FanTachService.MotherboardSnapshots;
        var usesReflectionForTach = motherboardSnapshots.Count > 0;
        var canReadFanRpm = motherboardSnapshots.Any(snapshot => snapshot.Fans.Any(rpm => rpm.HasValue));

        var tier = MotherboardFanProfiles.IsVerified(profile)
            ? HardwareMappingTier.Verified
            : string.IsNullOrWhiteSpace(motherboardName)
                ? HardwareMappingTier.Unknown
                : HardwareMappingTier.Fallback;

        var mappingSummary = tier switch
        {
            HardwareMappingTier.Verified => $"已验证 · {motherboardName}",
            HardwareMappingTier.Fallback => $"未验证映射 · {motherboardName ?? "未知主板"}",
            _ => "未识别主板，使用通用 fallback 映射"
        };
        var limitations = new List<string>();
        if (!hasControllers)
            limitations.Add("PWM 写入不可用");
        if (!canReadFanRpm)
            limitations.Add("主板转速读取不可用");
        var summary = limitations.Count == 0
            ? mappingSummary
            : $"{mappingSummary} · {string.Join(" · ", limitations)}";

        return new HardwareCapability(
            tier,
            motherboardName,
            chipName,
            CanWriteFanPwm: hasControllers,
            CanReadFanRpm: canReadFanRpm,
            UsesReflectionForTach: usesReflectionForTach,
            RequiresAdministrator: true,
            Summary: summary);
    }
}
