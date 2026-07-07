using FanTuner.HAL.Abstractions;
using FanTuner.HAL.Tach;

namespace FanTuner.HAL;

public interface IHardwareSession : IAsyncDisposable
{
    IReadOnlyList<IFanController> FanControllers { get; }
    IReadOnlyList<ISensorProvider> SensorProviders { get; }
    IFanTachService FanTachService { get; }
    Task InitializeAsync(CancellationToken cancellationToken = default);
}
