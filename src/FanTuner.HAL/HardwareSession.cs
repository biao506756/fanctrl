using FanTuner.HAL.Abstractions;
using FanTuner.HAL.Providers;
using FanTuner.HAL.Tach;
using LibreHardwareMonitor.Hardware;
using Microsoft.Extensions.Logging;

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
        IsMemoryEnabled = true,
        IsPsuEnabled = false
    };

    private readonly IPluginLoader? _pluginLoader;
    private readonly ILogger<HardwareSession> _logger;
    private readonly List<IFanController> _fanControllers = [];
    private readonly List<ISensorProvider> _sensorProviders = [];
    private readonly List<IFanTunerPlugin> _loadedPlugins = [];
    private FanTachService? _fanTachService;
    private bool _initialized;

    public HardwareSession(
        IPluginLoader? pluginLoader = null,
        ILogger<HardwareSession>? logger = null)
    {
        _pluginLoader = pluginLoader;
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<HardwareSession>.Instance;
    }

    public bool IsInitialized => _initialized;
    public IReadOnlyList<IFanController> FanControllers => _fanControllers;
    public IReadOnlyList<ISensorProvider> SensorProviders => _sensorProviders;
    public IReadOnlyList<IFanTunerPlugin> LoadedPlugins => _loadedPlugins;
    public IFanTachService FanTachService => _fanTachService
        ?? throw new InvalidOperationException("Hardware session is not initialized.");

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_initialized)
            return;

        _computer.Open();
        _fanTachService = new FanTachService(_computer);
        _sensorProviders.Add(new LibreHardwareSensorProvider(_computer));

        foreach (var hardware in _computer.Hardware)
            DetectControllers(hardware);

        _initialized = true;

        await AttachPluginsAsync(cancellationToken);
    }

    private async Task AttachPluginsAsync(CancellationToken cancellationToken)
    {
        if (_pluginLoader is null)
            return;

        var plugins = await _pluginLoader.LoadPluginsAsync(cancellationToken);
        foreach (var plugin in plugins)
        {
            var sensors = plugin.GetSensorProviders();
            var controllers = plugin.GetFanControllers();

            _sensorProviders.AddRange(sensors);
            _fanControllers.AddRange(controllers);
            _loadedPlugins.Add(plugin);

            _logger.LogInformation(
                "Attached plugin {Name} v{Version} ({SensorCount} sensors, {ControllerCount} controllers)",
                plugin.Name,
                plugin.Version,
                sensors.Count,
                controllers.Count);
        }
    }

    private void DetectControllers(IHardware hardware)
    {
        foreach (var subHardware in hardware.SubHardware)
            DetectControllers(subHardware);

        var controller = SuperIOAutoDetector.TryCreateController(hardware, _fanTachService!);
        if (controller is not null)
            _fanControllers.Add(controller);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var controller in _fanControllers)
            await controller.DisposeAsync();

        if (_initialized)
            _computer.Close();
    }
}
