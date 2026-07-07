using FanTuner.Domain.Enums;

namespace FanTuner.Domain.ValueObjects;

public sealed record SafetyAlert(
    SafetyAlertSeverity Severity,
    string Message,
    string? ChannelId = null);
