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
        existing.HasCompletedFirstRun = HasCompletedFirstRun;
        existing.FirstRunCompletedVersion = FirstRunCompletedVersion;
        await _configRepository.SaveAsync(existing, cancellationToken);
    }
}
