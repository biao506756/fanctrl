namespace FanTuner.Presentation.Controls;

internal sealed record FanCurveAxisLabelSet(
    IReadOnlyList<string> Horizontal,
    IReadOnlyList<string> Vertical);

internal static class FanCurveAxisLabels
{
    public static FanCurveAxisLabelSet Create(float minTemperature, float maxTemperature)
    {
        var midpoint = (minTemperature + maxTemperature) / 2f;
        return new FanCurveAxisLabelSet(
            [$"{minTemperature:F0}°", $"{midpoint:F0}°", $"{maxTemperature:F0}°"],
            ["100%", "50%", "0%"]);
    }
}
