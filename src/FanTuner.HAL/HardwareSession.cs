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
    private readonly Action<Computer> _openComputer;
    private readonly List<IFanController> _fanControllers = [];
    private readonly List<ISensorProvider> _sensorProviders = [];
    private readonly List<IFanTunerPlugin> _loadedPlugins = [];
    private FanTachService? _fanTachService;
    private bool _initialized;
    private bool _controlAvailable;

    /// <summary>
    /// Test seam: opens the LHM computer. Defaults to <c>c.Open()</c>; overridable by unit tests
    /// that need to simulate a HAL initialization failure without touching the real driver.
    /// </summary>
    public HardwareSession(
        IPluginLoader? pluginLoader = null,
        ILogger<HardwareSession>? logger = null,
        Action<Computer>? openComputer = null)
    {
        _pluginLoader = pluginLoader;
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<HardwareSession>.Instance;
        _openComputer = openComputer ?? (c => c.Open());
    }

    public bool IsInitialized => _initialized;

    /// <summary>
    /// <c>false</c> when HAL initialization failed (read-only monitoring mode) or when no fan
    /// controller was detected. The process never crashes on HAL init failure — the session
    /// degrades to monitoring and exposes this flag so the UI / control loop can react.
    /// </summary>
    public bool IsControlAvailable => _controlAvailable;

    public IReadOnlyList<IFanController> FanControllers => _fanControllers;
    public IReadOnlyList<ISensorProvider> SensorProviders => _sensorProviders;
    public IReadOnlyList<IFanTunerPlugin> LoadedPlugins => _loadedPlugins;
    public IFanTachService FanTachService => _fanTachService
        ?? throw new InvalidOperationException("Hardware session is not initialized.");

    /// <summary>
    /// Raised when HAL initialization fails. Lets the UI / telemetry surface a clear
    /// "fan control unavailable (monitoring mode)" notice without crashing the process.
    /// </summary>
    public event EventHandler<HardwareInitializationFailedEventArgs>? InitializationFailed;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_initialized)
            return;

        try
        {
            _openComputer(_computer);
            _fanTachService = new FanTachService(_computer);
            _sensorProviders.Add(new LibreHardwareSensorProvider(_computer));

            foreach (var hardware in _computer.Hardware)
                DetectControllers(hardware);

            _initialized = true;
            _controlAvailable = _fanControllers.Count > 0;
        }
        catch (Exception ex)
        {
            // P0-1: 启动期 HAL 初始化失败绝不能冒泡崩溃进程（尤其 OnStartup 是 async void）。
            // 进入只读监控模式：能观测、不能写占空比。记录日志并抛出可观测事件，但不重抛。
            _logger.LogError(
                ex,
                "HAL 初始化失败：进入只读监控模式（无法设置风扇占空比）。原因：{Message}",
                ex.Message);
            _initialized = true;
            _controlAvailable = false;
            InitializationFailed?.Invoke(this, new HardwareInitializationFailedEventArgs(ex));
        }
        finally
        {
            // 插件加载独立于 LHM 核心初始化：即使核心失败也不能让插件异常再次冒泡。
            try
            {
                await AttachPluginsAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "插件加载失败（不影响监控模式）。");
            }
        }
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
        {
            try
            {
                _computer.Close();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "关闭 HAL 会话时出错（已忽略）。");
            }
        }
    }
}

/// <summary>
/// Carries the exception that caused <see cref="HardwareSession"/> to enter read-only
/// monitoring mode. Raised by <see cref="HardwareSession.InitializationFailed"/>.
/// </summary>
public sealed class HardwareInitializationFailedEventArgs : EventArgs
{
    public HardwareInitializationFailedEventArgs(Exception error) => Error = error;

    public Exception Error { get; }
}
