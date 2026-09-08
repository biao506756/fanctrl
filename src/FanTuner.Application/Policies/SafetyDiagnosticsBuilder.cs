using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Policies;

public sealed class SafetyDiagnosticsBuilder
{
    private readonly PumpSafetyPolicy _pumpSafety;

    public SafetyDiagnosticsBuilder(PumpSafetyPolicy pumpSafety)
    {
        _pumpSafety = pumpSafety;
    }

    public (IReadOnlyList<SafetyAlert> Alerts, SafetyState? ElevatedSafety, string? AdditionalMessage) Build(
        TelemetrySnapshot snapshot,
        SafetyState currentSafety,
        HardwareCapability? capability)
    {
        var alerts = new List<SafetyAlert>();

        if (capability is { MappingTier: HardwareMappingTier.Fallback })
        {
            alerts.Add(new SafetyAlert(
                SafetyAlertSeverity.Warning,
                "当前主板使用未验证映射，通道对应关系可能不准确"));
        }
        else if (capability is { MappingTier: HardwareMappingTier.Unknown })
        {
            alerts.Add(new SafetyAlert(
                SafetyAlertSeverity.Warning,
                "未识别主板型号，风扇通道映射为通用 fallback"));
        }

        if (capability is { CanWriteFanPwm: false })
        {
            alerts.Add(new SafetyAlert(
                SafetyAlertSeverity.Warning,
                "PWM 写入不可用；当前仅监控，请安装 PawnIO 并确认管理员权限"));
        }

        if (capability is { CanReadFanRpm: false })
        {
            alerts.Add(new SafetyAlert(
                SafetyAlertSeverity.Warning,
                "主板风扇转速读取不可用，请在硬件诊断中核对 Tach 通道"));
        }

        alerts.AddRange(_pumpSafety.Evaluate(snapshot.Fans));

        SafetyState? elevated = null;
        string? message = null;

        if (currentSafety == SafetyState.Normal
            && alerts.Any(a => a.Severity == SafetyAlertSeverity.Critical && a.ChannelId is not null))
        {
            var pumpAlert = alerts.First(a => a.Severity == SafetyAlertSeverity.Critical);
            elevated = SafetyState.PumpDegraded;
            message = pumpAlert.Message;
        }

        return (alerts, elevated, message);
    }
}
