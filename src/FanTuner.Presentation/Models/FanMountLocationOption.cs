using FanTuner.Domain.Enums;

namespace FanTuner.Presentation.Models;

public sealed record FanMountLocationOption(FanMountLocation Location, string Title)
{
    public static IReadOnlyList<FanMountLocationOption> All { get; } =
    [
        new(FanMountLocation.Unknown, "未标注"),
        new(FanMountLocation.Front, "前部"),
        new(FanMountLocation.Rear, "后部"),
        new(FanMountLocation.Top, "顶部"),
        new(FanMountLocation.Bottom, "底部"),
        new(FanMountLocation.Side, "侧部"),
        new(FanMountLocation.Radiator, "冷排")
    ];
}
