namespace FanTuner.HAL.Abstractions;

public interface IPluginLoader
{
    Task<IReadOnlyList<IFanTunerPlugin>> LoadPluginsAsync(CancellationToken cancellationToken = default);
}
