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

        var tier = MotherboardFanProfiles.IsVerified(profile)
            ? HardwareMappingTier.Verified
            : string.IsNullOrWhiteSpace(motherboardName)
                ? HardwareMappingTier.Unknown
                : HardwareMappingTier.Fallback;

        var summary = tier switch
        {
            HardwareMappingTier.Verified => $"已验证 · {motherboardName}",
            HardwareMappingTier.Fallback => $"未验证映射 · {motherboardName ?? "未知主板"}",
            _ => "未识别主板，使用通用 fallback 映射"
        };

        return new HardwareCapability(
            tier,
            motherboardName,
            chipName,
            CanWriteFanPwm: hasControllers,
            CanReadFanRpm: true,
            UsesReflectionForTach: true,
            RequiresAdministrator: true,
            Summary: summary);
    }
}
