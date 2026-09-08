using FanTuner.Domain.Enums;

namespace FanTuner.Presentation.Models;

public sealed record AirflowRoleOption(AirflowRole Role, string Title)
{
    public static IReadOnlyList<AirflowRoleOption> All { get; } =
    [
        new(AirflowRole.Unknown, "未标注（保留原策略）"),
        new(AirflowRole.Intake, "进风"),
        new(AirflowRole.Exhaust, "出风"),
        new(AirflowRole.Radiator, "冷排 / CPU 风道")
    ];
}
