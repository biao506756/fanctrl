namespace FanTuner.Presentation.Models;

public sealed class DutyPreset
{
    public required byte Value { get; init; }
    public required string Label { get; init; }

    public static IReadOnlyList<DutyPreset> All { get; } =
    [
        new() { Value = 30, Label = "静音 30%" },
        new() { Value = 50, Label = "均衡 50%" },
        new() { Value = 70, Label = "性能 70%" },
        new() { Value = 100, Label = "全速 100%" }
    ];
}
