using FanTuner.Infrastructure.Persistence;
using FanTuner.Presentation.Models;

namespace FanTuner.Presentation.Services;

public sealed class AppSettingsService
{
    private readonly IConfigRepository _configRepository;

    public AppSettingsService(IConfigRepository configRepository)
    {
        _configRepository = configRepository;
    }

    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; }
    public bool OverlayVisible { get; set; }
    public OverlayMode OverlayMode { get; set; } = OverlayMode.Compact;
    public double OverlayOpacity { get; set; } = 0.92;
    public double OverlayLeft { get; set; } = 100;
    public double OverlayTop { get; set; } = 100;
    public bool OverlayShowCpuClock { get; set; } = true;
    public bool OverlayShowGpuTemp { get; set; } = true;
    public bool OverlayShowGpuPower { get; set; } = true;
    public bool OverlayShowFanAverage { get; set; } = true;
    public bool OverlayShowPump { get; set; } = true;
    public bool OverlayShowFanSummary { get; set; } = true;
    public bool HasCompletedFirstRun { get; set; }
    public string FirstRunCompletedVersion { get; set; } = string.Empty;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        var config = await _configRepository.LoadAsync(cancellationToken);
        StartWithWindows = config.StartWithWindows;
        StartMinimized = config.StartMinimized;
        OverlayVisible = config.OverlayVisible;
        OverlayMode = Enum.TryParse<OverlayMode>(config.OverlayMode, out var mode) ? mode : OverlayMode.Compact;
        OverlayOpacity = config.OverlayOpacity is > 0 and <= 1 ? config.OverlayOpacity : 0.92;
        OverlayLeft = config.OverlayLeft;
        OverlayTop = config.OverlayTop;
        OverlayShowCpuClock = config.OverlayShowCpuClock;
        OverlayShowGpuTemp = config.OverlayShowGpuTemp;
        OverlayShowGpuPower = config.OverlayShowGpuPower;
        OverlayShowFanAverage = config.OverlayShowFanAverage;
        OverlayShowPump = config.OverlayShowPump;
        OverlayShowFanSummary = config.OverlayShowFanSummary;
        HasCompletedFirstRun = config.HasCompletedFirstRun;
        FirstRunCompletedVersion = config.FirstRunCompletedVersion ?? string.Empty;
    }

    public async Task SaveAsync(CancellationToken cancellationToken = default)
    {
        var existing = await _configRepository.LoadAsync(cancellationToken);
        existing.StartWithWindows = StartWithWindows;
        existing.StartMinimized = StartMinimized;
        existing.OverlayVisible = OverlayVisible;
        existing.OverlayMode = OverlayMode.ToString();
        existing.OverlayOpacity = OverlayOpacity;
        existing.OverlayLeft = OverlayLeft;
        existing.OverlayTop = OverlayTop;
        existing.OverlayShowCpuClock = OverlayShowCpuClock;
        existing.OverlayShowGpuTemp = OverlayShowGpuTemp;
        existing.OverlayShowGpuPower = OverlayShowGpuPower;
        existing.OverlayShowFanAverage = OverlayShowFanAverage;
        existing.OverlayShowPump = OverlayShowPump;
        existing.OverlayShowFanSummary = OverlayShowFanSummary;
        existing.HasCompletedFirstRun = HasCompletedFirstRun;
        existing.FirstRunCompletedVersion = FirstRunCompletedVersion;
        await _configRepository.SaveAsync(existing, cancellationToken);
    }
}
