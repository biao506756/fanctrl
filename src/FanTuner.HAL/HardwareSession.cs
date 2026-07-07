using FanTuner.HAL.Abstractions;
using FanTuner.HAL.Providers;
using FanTuner.HAL.Tach;
using LibreHardwareMonitor.Hardware;

namespace FanTuner.HAL;

public sealed class HardwareSession : IHardwareSession
{
    private readonly Computer _computer = new()
    {
        IsCpuEnabled = true,
        IsGpuEnabled = true,
        IsMotherboardEnabled = true,
        IsControllerEnabled = true,
        IsStorageEnabled = false,
        IsNetworkEnabled = false,
        IsMemoryEnabled = false,
        IsPsuEnabled = false
    };

    private readonly List<IFanController> _fanControllers = [];
    private readonly List<ISensorProvider> _sensorProviders = [];
    private FanTachService? _fanTachService;
    private bool _initialized;

    public IReadOnlyList<IFanController> FanControllers => _fanControllers;
    public IReadOnlyList<ISensorProvider> SensorProviders => _sensorProviders;
    public IFanTachService FanTachService => _fanTachService
        ?? throw new InvalidOperationException("Hardware session is not initialized.");

    public Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_initialized)
            return Task.CompletedTask;

        _computer.Open();
        _fanTachService = new FanTachService(_computer);
        _sensorProviders.Add(new LibreHardwareSensorProvider(_computer));

        foreach (var hardware in _computer.Hardware)
            DetectControllers(hardware);

        _initialized = true;
        return Task.CompletedTask;
    }

    private void DetectControllers(IHardware hardware)
    {
        foreach (var subHardware in hardware.SubHardware)
            DetectControllers(subHardware);

        var controller = SuperIOAutoDetector.TryCreateController(hardware, _fanTachService!);
        if (controller is not null)
            _fanControllers.Add(controller);
    }

    public ValueTask DisposeAsync()
    {
        foreach (var controller in _fanControllers)
            controller.DisposeAsync().AsTask().GetAwaiter().GetResult();

        _computer.Close();
        return ValueTask.CompletedTask;
    }
}
