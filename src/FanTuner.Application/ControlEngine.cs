using FanTuner.Application.ControlLoop;
using FanTuner.Application.Diagnostics;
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
    private readonly FanDebugSessionService _fanDebugSessions;
    private readonly TimeSpan _loopInterval = TimeSpan.FromSeconds(1);
    private readonly SemaphoreSlim _lifecycleGate = new(1, 1);

    private CancellationTokenSource? _loopCts;
    private Task? _loopTask;
    private readonly List<ThermalZone> _zones = [];
    private bool _controlWasActive;
    private bool _isInitialized;
    private HardwareCapability? _capability;

    public event EventHandler<ControlEngineState>? StateUpdated;

    public HardwareCapability? Capability => _capability;
    public bool IsInitialized => _isInitialized;
    public bool IsRunning => _loopCts is not null;

    public ControlEngine(
        IHardwareSession hardwareSession,
        ProfileManager profileManager,
        TelemetrySampler sampler,
        ControlPolicyEngine policyEngine,
        FanActuator actuator,
        ControlStateBuilder stateBuilder,
        HardwareCapabilityEvaluator capabilityEvaluator,
        TelemetryHistoryBuffer historyBuffer,
        ILogger<ControlEngine> logger,
        FanDebugSessionService? fanDebugSessions = null)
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
        _fanDebugSessions = fanDebugSessions ?? new FanDebugSessionService();
    }

    public IReadOnlyList<ThermalZone> Zones => _zones;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycleGate.WaitAsync(cancellationToken);
        try
        {
            await InitializeCoreAsync(cancellationToken);
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycleGate.WaitAsync(cancellationToken);
        try
        {
            if (_loopCts is not null)
                return;

            await InitializeCoreAsync(cancellationToken);
            _actuator.ResetSuspension();

            _loopCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _loopTask = RunLoopAsync(_loopCts.Token);
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    private async Task InitializeCoreAsync(CancellationToken cancellationToken)
    {
        if (_isInitialized)
            return;

        await _hardwareSession.InitializeAsync(cancellationToken);
        BuildZonesFromHardware();
        _profileManager.EnsureChannelPolicies(_zones.SelectMany(z => z.Fans));
        _capability = _capabilityEvaluator.Evaluate(_hardwareSession);
        _logger.LogInformation("Hardware capability: {Summary}", _capability.Summary);
        _isInitialized = true;
    }

    public async Task StopAsync()
    {
        _fanDebugSessions.Cancel("控制循环已停止，已恢复自动控制");
        CancellationTokenSource? loopCts;
        Task? loopTask;

        await _lifecycleGate.WaitAsync();
        try
        {
            if (_loopCts is null)
                return;

            loopCts = _loopCts;
            loopTask = _loopTask;
            _loopCts = null;
            _loopTask = null;
            loopCts.Cancel();
        }
        finally
        {
            _lifecycleGate.Release();
        }

        if (loopTask is not null)
        {
            try
            {
                await loopTask;
            }
            catch (OperationCanceledException) when (loopCts.IsCancellationRequested)
            {
                // Normal shutdown while waiting for the next sample.
            }
        }

        await ApplyExitFallbackAsync();

        loopCts.Dispose();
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

            try
            {
                await Task.Delay(_loopInterval, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task TickAsync(CancellationToken cancellationToken)
    {
        var snapshot = await _sampler.SampleAsync(_zones, cancellationToken);
        var profile = _profileManager.GetActiveProfile();

        var baselinePlan = _policyEngine.BuildPlan(snapshot, profile, _actuator.IsControlSuspended);
        var allowsDebug = baselinePlan.Safety == SafetyState.Normal
                          && snapshot.CpuTemperature.Value < 80f;
        _fanDebugSessions.UpdateControlSafety(
            allowsDebug,
            baselinePlan.Safety != SafetyState.Normal
                ? "安全保护已接管，已恢复自动控制"
                : "CPU 温度达到 80°C，已恢复自动控制");

        var debugOverride = _fanDebugSessions.GetActiveOverride();
        var plan = debugOverride is null
            ? baselinePlan
            : _policyEngine.BuildPlan(snapshot, profile, _actuator.IsControlSuspended, debugOverride, updateAdaptiveState: false);
        var actuatorResult = await _actuator.ApplyAsync(plan, snapshot, cancellationToken);
        if (actuatorResult.Channels.Any(channel => !channel.WriteSucceeded))
            _fanDebugSessions.Cancel("PWM 写入失败，已恢复自动控制");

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
        _lifecycleGate.Dispose();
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

    public async Task<bool> TrySwitchActiveProfileAsync(string name, CancellationToken cancellationToken = default)
    {
        if (_profileManager.Profiles.All(profile =>
                !profile.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            return false;

        _fanDebugSessions.Cancel("已切换 Profile，已恢复自动控制");
        _policyEngine.ResetAdaptiveState();
        return await _profileManager.TrySwitchActiveProfileAsync(name, cancellationToken);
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
    IReadOnlyList<SafetyAlert>? Alerts = null,
    IReadOnlyList<FanControlTarget>? ControlTargets = null);
