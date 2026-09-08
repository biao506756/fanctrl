using FanTuner.Domain.ValueObjects;
using System.Collections.Concurrent;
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
    public bool HasCompletedFirstRun { get; set; }
    public string FirstRunCompletedVersion { get; set; } = string.Empty;
    public List<ControlProfile> Profiles { get; set; } = [];
    public string ActiveProfileName { get; set; } = "Default";
}

public interface IConfigRepository
{
    Task<AppConfiguration> LoadAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(AppConfiguration configuration, CancellationToken cancellationToken = default);
    Task UpdateAsync(Action<AppConfiguration> update, CancellationToken cancellationToken = default);
}

public sealed class JsonConfigRepository : IConfigRepository
{
    private readonly string _configPath;
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _gate;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public JsonConfigRepository(string configPath)
    {
        _configPath = Path.GetFullPath(configPath);
        _gate = Gates.GetOrAdd(_configPath, _ => new SemaphoreSlim(1, 1));
    }

    public async Task<AppConfiguration> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try { return await LoadCoreAsync(cancellationToken); }
        finally { _gate.Release(); }
    }

    private async Task<AppConfiguration> LoadCoreAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_configPath))
            return new AppConfiguration();

        await using var stream = File.OpenRead(_configPath);
        return await JsonSerializer.DeserializeAsync<AppConfiguration>(stream, JsonOptions, cancellationToken)
               ?? new AppConfiguration();
    }

    public async Task SaveAsync(AppConfiguration configuration, CancellationToken cancellationToken = default)
    {
        // Snapshot before yielding, so a caller cannot change the queued write.
        var json = JsonSerializer.SerializeToUtf8Bytes(configuration, JsonOptions);
        await _gate.WaitAsync(cancellationToken);
        try { await SaveCoreAsync(json, cancellationToken); }
        finally { _gate.Release(); }
    }

    public async Task UpdateAsync(Action<AppConfiguration> update, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var configuration = await LoadCoreAsync(cancellationToken);
            update(configuration);
            await SaveCoreAsync(JsonSerializer.SerializeToUtf8Bytes(configuration, JsonOptions), cancellationToken);
        }
        finally { _gate.Release(); }
    }

    private async Task SaveCoreAsync(byte[] json, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_configPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var tempPath = _configPath + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(tempPath, json, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(tempPath, _configPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }
}
