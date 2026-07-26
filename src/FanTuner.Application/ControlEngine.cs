using FanTuner.Application.ControlLoop;
using FanTuner.Application.History;
using FanTuner.Application.Policies;
using FanTuner.Domain.Entities;
using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL;
using Microsoft.Extensions.Logging;

namespace FanTuner.Application;

public sealed class ControlEngine : IAsyncDisposable
{
    private readonly IHardwareSession _hardwareSession;
    private readonly ProfileManager _profileManager;
    private readonly TelemetrySampler _sampler;
    private readonly ControlPolicyEngine _policyEngine;
    private readonly FanActuator _actuator;
    private readonly ControlStateBuilder _stateBuilder;
    private readonly HardwareCapabilityEvaluator _capabilityEvaluator;
    private readonly TelemetryHistoryBuffer _historyBuffer;
    private readonly ILogger<ControlEngine> _logger;
    private readonly TimeSpan _loopInterval = TimeSpan.FromSeconds(1);

    private CancellationTokenSource? _loopCts;
    private Task? _loopTask;
    private readonly List<ThermalZone> _zones = [];
    private bool _controlWasActive;
    private HardwareCapability? _capability;

    public event EventHandler<ControlEngineState>? StateUpdated;

    public HardwareCapability? Capability => _capability;

    public ControlEngine(
        IHardwareSession hardwareSession,
        ProfileManager profileManager,
        TelemetrySampler sampler,
        ControlPolicyEngine policyEngine,
        FanActuator actuator,
        ControlStateBuilder stateBuilder,
        HardwareCapabilityEvaluator capabilityEvaluator,
        TelemetryHistoryBuffer historyBuffer,
        ILogger<ControlEngine> logger)
    {
        _hardwareSession = hardwareSession;
        _profileManager = profileManager;
        _sampler = sampler;
        _policyEngine = policyEngine;
        _actuator = actuator;
        _stateBuilder = stateBuilder;
        _capabilityEvaluator = capabilityEvaluator;
        _historyBuffer = historyBuffer;
        _logger = logger;
    }

    public IReadOnlyList<ThermalZone> Zones => _zones;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _hardwareSession.InitializeAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            // P0-1 兜底：即便某个 IHardwareSession 实现在上游未兜住异常，这里也保证不冒泡崩溃。
            // 进入只读监控模式（不写 PWM、不启动控制循环）。
            _logger.LogError(ex, "HAL 初始化失败，进入只读监控模式（风扇控制不可用）。");
            _capability = BuildDegradedCapability("风扇控制不可用（监控模式）· 初始化异常");
            return;
        }

        if (!_hardwareSession.IsControlAvailable)
        {
            // P0-1：HAL 初始化成功但无可控风扇（例如 LHM 驱动不可用 / 无管理员权限）。
            // 进入只读监控模式：不启动控制循环、不写占空比、不访问 FanTachService。
            _logger.LogWarning("HAL 未提供风扇控制能力，进入只读监控模式（不启动控制循环）。");
            _capability = BuildDegradedCapability("风扇控制不可用（监控模式）");
            return;
        }

        if (_hardwareSession.LoadedPlugins.Count > 0)
        {
            _logger.LogInformation(
                "Control engine attached {PluginCount} plugin(s)",
                _hardwareSession.LoadedPlugins.Count);
        }

        BuildZonesFromHardware();
        _profileManager.EnsureChannelPolicies(_zones.SelectMany(z => z.Fans));
        _capability = _capabilityEvaluator.Evaluate(_hardwareSession);
        _logger.LogInformation("Hardware capability: {Summary}", _capability.Summary);
        _actuator.ResetSuspension();

        _loopCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _loopTask = RunLoopAsync(_loopCts.Token);
    }

    private static HardwareCapability BuildDegradedCapability(string summary) =>
        new(
            HardwareMappingTier.Unknown,
            MotherboardName: null,
            SuperIoChipName: null,
            CanWriteFanPwm: false,
            CanReadFanRpm: false,
            UsesReflectionForTach: false,
            RequiresAdministrator: true,
            Summary: summary);

    public async Task StopAsync()
    {
        if (_loopCts is null)
            return;

        _loopCts.Cancel();
        if (_loopTask is not null)
            await _loopTask;

        await ApplyExitFallbackAsync();

        _loopCts.Dispose();
        _loopCts = null;
    }

    private void BuildZonesFromHardware()
    {
        _zones.Clear();

        var defaultProfile = _profileManager.GetActiveProfile();
        var zone = new ThermalZone
        {
            Name = "System",
            ZoneType = ZoneType.Cpu,
            ActiveProfile = defaultProfile
        };

        foreach (var controller in _hardwareSession.FanControllers)
        {
            foreach (var fanInfo in controller.DetectFans())
            {
                zone.Fans.Add(new Fan
                {
                    Index = fanInfo.Index,
                    Name = fanInfo.Name,
                    DisplayName = fanInfo.Name,
                    ControllerId = controller.Id,
                    ChipName = controller.ChipName,
                    IsControllable = true,
                    Role = fanInfo.Role,
                    IsPump = fanInfo.Role == FanRole.Pump
                });
            }
        }

        _hardwareSession.FanTachService.Refresh();
        foreach (var gpuFan in _hardwareSession.FanTachService.GpuFans)
        {
            zone.Fans.Add(new Fan
            {
                Index = zone.Fans.Count,
                Name = gpuFan.SensorName,
                DisplayName = "显卡风扇",
                ControllerId = "gpu:" + gpuFan.HardwareIdentifier,
                ChipName = gpuFan.HardwareName,
                IsControllable = false,
                IsGpu = true,
                Role = FanRole.Gpu
            });
        }

        _zones.Add(zone);
    }

    private async Task RunLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await TickAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Control loop tick failed");
            }

            await Task.Delay(_loopInterval, cancellationToken);
        }
    }

    private async Task TickAsync(CancellationToken cancellationToken)
    {
        var snapshot = await _sampler.SampleAsync(_zones, cancellationToken);
        var profile = _profileManager.GetActiveProfile();

        var plan = _policyEngine.BuildPlan(snapshot, profile, _actuator.IsControlSuspended);
        var actuatorResult = await _actuator.ApplyAsync(plan, snapshot, cancellationToken);

        if (plan.Targets.Any(t => t.ShouldWrite))
            _controlWasActive = true;

        var state = _stateBuilder.Build(snapshot, plan, actuatorResult, _zones, _capability);
        _historyBuffer.Record(state);
        StateUpdated?.Invoke(this, state);
    }

    private async Task ApplyExitFallbackAsync()
    {
        if (!_controlWasActive || _zones.Count == 0)
            return;

        try
        {
            var snapshot = await _sampler.SampleAsync(_zones, CancellationToken.None);
            var controllable = snapshot.Fans.Where(f => f.IsControllable && !f.IsGpu).ToList();
            if (controllable.Count == 0)
                return;

            var plan = _policyEngine.BuildExitFallbackPlan(controllable);
            await _actuator.ApplyExitFallbackAsync(plan, CancellationToken.None);
            _logger.LogInformation("Applied exit fallback PWM ({Duty}%) to controllable fans", plan.Targets.FirstOrDefault()?.TargetDuty);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to apply exit fallback PWM");
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        await _hardwareSession.DisposeAsync();
    }

    public void EnsureChannelPoliciesFromActiveProfile()
    {
        if (_zones.Count == 0)
            return;

        _profileManager.EnsureChannelPolicies(_zones.SelectMany(z => z.Fans));
        var profile = _profileManager.GetActiveProfile();
        foreach (var zone in _zones)
            zone.ActiveProfile = profile;
    }
}

public sealed record ControlEngineState(
    IReadOnlyList<ThermalZone> Zones,
    IReadOnlyList<SensorReading> Sensors,
    DateTimeOffset Timestamp,
    SafetyState Safety = SafetyState.Normal,
    string? SafetyMessage = null,
    IReadOnlyList<TelemetryMetric>? Metrics = null,
    HardwareCapability? Capability = null,
    IReadOnlyList<SafetyAlert>? Alerts = null);
