namespace FanTuner.HAL.Abstractions;

public interface IFanTunerPlugin
{
    string Name { get; }
    string Version { get; }
    Task<PluginInitResult> InitializeAsync(CancellationToken cancellationToken = default);
    IReadOnlyList<ISensorProvider> GetSensorProviders();
    IReadOnlyList<IFanController> GetFanControllers();
}

public sealed record PluginInitResult(bool Success, string? ErrorMessage = null);
