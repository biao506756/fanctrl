using FanTuner.Domain.Enums;

namespace FanTuner.Presentation.Models;

public sealed class ControlModeOption
{
    public required ControlMode Mode { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string Icon { get; init; }

    public static IReadOnlyList<ControlModeOption> All { get; } =
    [
        new() { Mode = ControlMode.Curve, Title = "智能曲线", Description = "按温度自动调速", Icon = "📈" },
        new() { Mode = ControlMode.Manual, Title = "手动固定", Description = "锁定固定转速比", Icon = "🎚️" }
    ];
}
