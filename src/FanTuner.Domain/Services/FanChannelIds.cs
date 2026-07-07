namespace FanTuner.Domain.Services;

public static class FanChannelIds
{
    public static string Format(string controllerId, int fanIndex) => $"{controllerId}:{fanIndex}";
}
