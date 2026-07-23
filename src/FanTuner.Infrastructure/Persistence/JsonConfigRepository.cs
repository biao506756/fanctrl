using FanTuner.Domain.ValueObjects;
using System.Text.Json;

namespace FanTuner.Infrastructure.Persistence;

public sealed class AppConfiguration
{
    public int SchemaVersion { get; set; }
    public bool StartMinimized { get; set; }
    public bool StartWithWindows { get; set; }
    public bool OverlayVisible { get; set; }
    public string OverlayMode { get; set; } = "Compact";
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
    public List<ControlProfile> Profiles { get; set; } = [];
    public string ActiveProfileName { get; set; } = "Default";
}

public interface IConfigRepository
{
    Task<AppConfiguration> LoadAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(AppConfiguration configuration, CancellationToken cancellationToken = default);
}

public sealed class JsonConfigRepository : IConfigRepository
{
    private readonly string _configPath;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public JsonConfigRepository(string configPath)
    {
        _configPath = configPath;
    }

    public async Task<AppConfiguration> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_configPath))
            return new AppConfiguration();

        await using var stream = File.OpenRead(_configPath);
        return await JsonSerializer.DeserializeAsync<AppConfiguration>(stream, JsonOptions, cancellationToken)
               ?? new AppConfiguration();
    }

    public async Task SaveAsync(AppConfiguration configuration, CancellationToken cancellationToken = default)
    {
        var directory = Path.GetDirectoryName(_configPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var tempPath = _configPath + ".tmp";
        await using (var stream = File.Create(tempPath))
        {
            await JsonSerializer.SerializeAsync(stream, configuration, JsonOptions, cancellationToken);
        }

        File.Move(tempPath, _configPath, overwrite: true);
    }
}
