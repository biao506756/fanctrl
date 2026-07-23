using CommunityToolkit.Mvvm.ComponentModel;
using FanTuner.Domain.Enums;

namespace FanTuner.Presentation.Models;

/// <summary>
/// 曲线编辑器里参与多源混合的单个温度源的可编辑项。
/// <see cref="SourceId"/> 等于 <see cref="Mode"/> 的枚举名字符串，与
/// <see cref="FanTuner.Domain.Services.FanCurveCalculator"/> 多源温度字典的键一致。
/// 权重 <see cref="Weight"/> 为相对值（0–100），由 Domain 在合成时先归一化再加权。
/// </summary>
public sealed partial class SourceMixItem : ObservableObject
{
    /// <summary>温度源标识（<see cref="TemperatureSourceMode"/> 名称），对应 <see cref="FanTuner.Domain.ValueObjects.TemperatureSourceWeight.SourceId"/>。</summary>
    public string SourceId { get; init; } = string.Empty;

    /// <summary>对应的温度源枚举，用于解析与展示。</summary>
    public TemperatureSourceMode Mode { get; init; }

    /// <summary>UI 展示标题（取自 <see cref="TemperatureSourceOption.Title"/>）。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>相对权重 0–100。仅作为相对比例参与加权合成，绝对值无意义。</summary>
    [ObservableProperty]
    private double _weight = 50;
}
