using FanTuner.HAL.Abstractions;
using FanTuner.HAL.Tach;

namespace FanTuner.HAL;

public interface IHardwareSession : IAsyncDisposable
{
    bool IsInitialized { get; }

    /// <summary>
    /// <c>true</c> when the HAL initialized successfully AND at least one fan controller was detected,
    /// i.e. the app can write PWM duty cycles. <c>false</c> means the session is in read-only
    /// monitoring mode (sensors may still be observable, but fan control is unavailable).
    /// Consumers should degrade gracefully instead of attempting to set duty.
    /// </summary>
    bool IsControlAvailable { get; }

    IReadOnlyList<IFanController> FanControllers { get; }
    IReadOnlyList<ISensorProvider> SensorProviders { get; }
    IReadOnlyList<IFanTunerPlugin> LoadedPlugins { get; }
    IFanTachService FanTachService { get; }
    Task InitializeAsync(CancellationToken cancellationToken = default);
}
