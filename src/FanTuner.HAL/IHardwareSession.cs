using FanTuner.HAL.Abstractions;
using FanTuner.HAL.Tach;

namespace FanTuner.HAL;

public interface IHardwareSession : IAsyncDisposable
{
    bool IsInitialized { get; }
    IReadOnlyList<IFanController> FanControllers { get; }
    IReadOnlyList<ISensorProvider> SensorProviders { get; }
    IReadOnlyList<IFanTunerPlugin> LoadedPlugins { get; }
    IFanTachService FanTachService { get; }
    Task InitializeAsync(CancellationToken cancellationToken = default);
}
