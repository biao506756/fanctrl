namespace FanTuner.Domain.ValueObjects;

/// <summary>
/// 风扇曲线中参与多源混合的单个温度源及其权重。
/// <see cref="SourceId"/> 复用项目既有的温度源标识体系（如传感器 <c>Identifier</c>/<c>Name</c>，或 <c>TemperatureSourceMode</c> 名称），
/// 不另造枚举。多个源在 <see cref="FanCurve.SourceMix"/> 中先按权重归一化再加权合成温度。
/// </summary>
/// <param name="SourceId">温度源标识，须与传入 <see cref="FanCurveCalculator.Evaluate(FanCurve, float, System.Collections.Generic.IReadOnlyDictionary{string, float}?, FanTuner.Domain.ValueObjects.CurveEvaluation?, System.TimeSpan?)"/> 的温度字典键一致。</param>
/// <param name="Weight">非负权重；所有参与源的权重会先归一化，再用于加权。</param>
public sealed record TemperatureSourceWeight(string SourceId, double Weight);
