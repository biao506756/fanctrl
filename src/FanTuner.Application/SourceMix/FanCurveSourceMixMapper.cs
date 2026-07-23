using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.SourceMix;

/// <summary>
/// <see cref="FanCurve.SourceMix"/> 与 UI/VM 之间的框架无关映射逻辑。
/// 不依赖 <c>ObservableCollection</c> / <c>Dispatcher</c> / Presentation 层，
/// 因此可在 <c>FanTuner.Application.Tests</c> 中直接单测（CI headless 跑绿）。
/// </summary>
public static class FanCurveSourceMixMapper
{
    /// <summary>新增混合源时的默认权重（%）。</summary>
    public const double DefaultWeight = 50d;

    /// <summary>权重下限（%）。</summary>
    public const double MinWeight = 0d;

    /// <summary>权重上限（%）。</summary>
    public const double MaxWeight = 100d;

    /// <summary>
    /// 在现有源集合上追加一个候选源。
    /// 若候选已存在或不在 <paramref name="supported"/> 集合内，则原样返回（不重复添加）。
    /// 返回不可变语义：未变化时返回同一引用，变化时返回追加了候选（默认权重）的新列表。
    /// </summary>
    public static IReadOnlyList<SourceMixBinding> AddSource(
        IReadOnlyList<SourceMixBinding> current,
        TemperatureSourceMode candidate,
        IReadOnlySet<TemperatureSourceMode> supported)
    {
        if (current.Any(b => b.Mode == candidate) || !supported.Contains(candidate))
            return current;

        var list = current.ToList();
        list.Add(new SourceMixBinding(candidate, DefaultWeight));
        return list;
    }

    /// <summary>
    /// 将绑定项转换为 <see cref="FanCurve.SourceMix"/>。
    /// 空集合返回 <c>null</c>，与“未设置即 null”契约一致；权重会被夹取至 [<see cref="MinWeight"/>, <see cref="MaxWeight"/>]。
    /// 每个 <see cref="SourceMixBinding.Mode"/> 以枚举名原串（如 <c>"CpuCcdAverage"</c>）作为 <see cref="TemperatureSourceWeight.SourceId"/>。
    /// </summary>
    public static List<TemperatureSourceWeight>? ToWeights(IReadOnlyList<SourceMixBinding> bindings)
    {
        if (bindings.Count == 0)
            return null;

        return bindings
            .Select(b => new TemperatureSourceWeight(b.Mode.ToString(), Clamp(b.Weight)))
            .ToList();
    }

    /// <summary>
    /// 从 <see cref="FanCurve.SourceMix"/> 反向解析为绑定项。
    /// <c>null</c> 或空集合返回空数组；无法解析为 <see cref="TemperatureSourceMode"/> 的
    /// <see cref="TemperatureSourceWeight.SourceId"/> 被跳过（ignoreCase）；权重夹取至 [<see cref="MinWeight"/>, <see cref="MaxWeight"/>]。
    /// </summary>
    public static IReadOnlyList<SourceMixBinding> FromCurve(IReadOnlyList<TemperatureSourceWeight>? mix)
    {
        if (mix is null or { Count: 0 })
            return Array.Empty<SourceMixBinding>();

        var result = new List<SourceMixBinding>(mix.Count);
        foreach (var weight in mix)
        {
            if (Enum.TryParse<TemperatureSourceMode>(weight.SourceId, ignoreCase: true, out var mode))
                result.Add(new SourceMixBinding(mode, Clamp(weight.Weight)));
        }

        return result;
    }

    private static double Clamp(double weight) => Math.Clamp(weight, MinWeight, MaxWeight);
}

/// <summary>框架无关的多源混合绑定项：仅含温度源枚举与权重，不含 UI / 标题信息。</summary>
/// <param name="Mode">温度源枚举。</param>
/// <param name="Weight">权重（%），建议范围 [<see cref="FanCurveSourceMixMapper.MinWeight"/>, <see cref="FanCurveSourceMixMapper.MaxWeight"/>]。</param>
public readonly record struct SourceMixBinding(TemperatureSourceMode Mode, double Weight);
