using FanTuner.Application.ControlLoop;
using FanTuner.Application.Diagnostics;
using FanTuner.Application.History;
using FanTuner.Application.Policies;
using FanTuner.Application.Profiles;
using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL;
using FanTuner.HAL.Abstractions;
using FanTuner.HAL.Profiles;
using FanTuner.HAL.Tach;
using Microsoft.Extensions.Logging.Abstractions;

namespace FanTuner.Application.Tests;

public sealed class ControlEngineLifecycleTests
{
    [Fact]
    public async Task InitializeAsync_discovers_hardware_without_writing_until_StartAsync()
    {
        var controller = new RecordingFanController();
        var session = new RecordingHardwareSession(controller);
        var profileManager = new ProfileManager(new InMemoryProfilePersistence());
        await profileManager.InitializeAsync();

        var safety = new SafetyPolicy();
        var engine = CreateEngine(session, profileManager);

        await engine.InitializeAsync();

        Assert.True(engine.IsInitialized);
        Assert.False(engine.IsRunning);
        Assert.Single(engine.Zones.SelectMany(z => z.Fans));
        Assert.Equal(1, session.InitializeCount);
        Assert.Equal(0, controller.WriteCount);

        var updated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.StateUpdated += (_, _) => updated.TrySetResult();

        await engine.StartAsync();
        await updated.Task.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.True(engine.IsRunning);
        Assert.True(controller.WriteCount > 0);
        Assert.Equal(1, session.InitializeCount);

        await engine.StopAsync();
        Assert.False(engine.IsRunning);
        await engine.DisposeAsync();
    }

    [Fact]
    public async Task StopAsync_cancels_an_active_debug_session_even_before_control_starts()
    {
        var controller = new RecordingFanController();
        var session = new RecordingHardwareSession(controller);
        var profileManager = new ProfileManager(new InMemoryProfilePersistence());
        await profileManager.InitializeAsync();
        var debugSessions = new FanDebugSessionService();
        Assert.True(debugSessions.TryStartManual(
            "ctrl:test", 0, 60, FanRole.Cpu, TimeSpan.FromSeconds(30), out _));
        var engine = CreateEngine(session, profileManager, debugSessions);

        await engine.StopAsync();

        Assert.Null(debugSessions.GetActiveOverride());
        Assert.Equal("控制循环已停止，已恢复自动控制", debugSessions.GetState().LastEndReason);
        await engine.DisposeAsync();
    }

    [Fact]
    public async Task Safety_fallback_cancels_an_active_debug_session()
    {
        var controller = new RecordingFanController();
        var session = new RecordingHardwareSession(controller, cpuTemperature: 0f);
        var profileManager = new ProfileManager(new InMemoryProfilePersistence());
        await profileManager.InitializeAsync();
        var debugSessions = new FanDebugSessionService();
        Assert.True(debugSessions.TryStartManual(
            "ctrl:test", 0, 60, FanRole.Cpu, TimeSpan.FromSeconds(30), out _));
        var engine = CreateEngine(session, profileManager, debugSessions);
        var updated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.StateUpdated += (_, _) => updated.TrySetResult();

        await engine.StartAsync();
        await updated.Task.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Null(debugSessions.GetActiveOverride());
        Assert.Equal("安全保护已接管，已恢复自动控制", debugSessions.GetState().LastEndReason);
        await engine.StopAsync();
        await engine.DisposeAsync();
    }

    [Fact]
    public async Task Cpu_temperature_at_80_celsius_cancels_and_blocks_debug_sessions()
    {
        var controller = new RecordingFanController();
        var session = new RecordingHardwareSession(controller, cpuTemperature: 80f);
        var profileManager = new ProfileManager(new InMemoryProfilePersistence());
        await profileManager.InitializeAsync();
        var debugSessions = new FanDebugSessionService();
        Assert.True(debugSessions.TryStartManual(
            "ctrl:test", 0, 60, FanRole.Cpu, TimeSpan.FromSeconds(30), out _));
        var engine = CreateEngine(session, profileManager, debugSessions);
        var updated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.StateUpdated += (_, _) => updated.TrySetResult();

        await engine.StartAsync();
        await updated.Task.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Null(debugSessions.GetActiveOverride());
        Assert.Equal("CPU 温度达到 80°C，已恢复自动控制", debugSessions.GetState().LastEndReason);
        Assert.False(debugSessions.TryStartIdentification("ctrl:test", 0, 50, FanRole.Cpu, out var error));
        Assert.Equal("当前温度或控制状态不允许启动调试", error);
        await engine.StopAsync();
        await engine.DisposeAsync();
    }

    [Fact]
    public async Task A_pwm_write_failure_cancels_an_active_debug_session()
    {
        var controller = new RecordingFanController { ThrowOnWrite = true };
        var session = new RecordingHardwareSession(controller);
        var profileManager = new ProfileManager(new InMemoryProfilePersistence());
        await profileManager.InitializeAsync();
        var debugSessions = new FanDebugSessionService();
        Assert.True(debugSessions.TryStartManual(
            "ctrl:test", 0, 60, FanRole.Cpu, TimeSpan.FromSeconds(30), out _));
        var engine = CreateEngine(session, profileManager, debugSessions);
        var updated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.StateUpdated += (_, _) => updated.TrySetResult();

        await engine.StartAsync();
        await updated.Task.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Null(debugSessions.GetActiveOverride());
        Assert.Equal("PWM 写入失败，已恢复自动控制", debugSessions.GetState().LastEndReason);
        await engine.StopAsync();
        await engine.DisposeAsync();
    }

    [Fact]
    public async Task Profile_switch_cancels_debug_before_profile_persistence()
    {
        var controller = new RecordingFanController();
        var session = new RecordingHardwareSession(controller);
        var profileManager = new ProfileManager(new ThrowingSaveProfilePersistence());
        await profileManager.InitializeAsync();
        Assert.True(profileManager.TryCreateProfile("另一配置", ProfilePresetKind.Balanced, out _));

        var debugSessions = new FanDebugSessionService();
        Assert.True(debugSessions.TryStartManual(
            "ctrl:test", 0, 60, FanRole.Cpu, TimeSpan.FromSeconds(30), out _));
        var engine = CreateEngine(session, profileManager, debugSessions);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => engine.TrySwitchActiveProfileAsync("另一配置"));

        Assert.Null(debugSessions.GetActiveOverride());
        Assert.Equal("已切换 Profile，已恢复自动控制", debugSessions.GetState().LastEndReason);
        await engine.DisposeAsync();
    }

    private static ControlEngine CreateEngine(
        IHardwareSession session,
        ProfileManager profileManager,
        FanDebugSessionService? debugSessions = null)
    {
        var safety = new SafetyPolicy();
        return new ControlEngine(
            session,
            profileManager,
            new TelemetrySampler(session),
            new ControlPolicyEngine(safety),
            new FanActuator(session, NullLogger<FanActuator>.Instance),
            new ControlStateBuilder(safety, new SafetyDiagnosticsBuilder(new PumpSafetyPolicy())),
            new HardwareCapabilityEvaluator(),
            new TelemetryHistoryBuffer(),
            NullLogger<ControlEngine>.Instance,
            debugSessions);
    }

    private sealed class RecordingHardwareSession : IHardwareSession
    {
        public RecordingHardwareSession(IFanController controller, float cpuTemperature = 55f)
        {
            FanControllers = [controller];
            SensorProviders = [new CpuSensorProvider(cpuTemperature)];
            FanTachService = new StubTachService();
        }

        public int InitializeCount { get; private set; }
        public IReadOnlyList<IFanController> FanControllers { get; }
        public IReadOnlyList<ISensorProvider> SensorProviders { get; }
        public IFanTachService FanTachService { get; }

        public Task InitializeAsync(CancellationToken cancellationToken = default)
        {
            InitializeCount++;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class RecordingFanController : IFanController
    {
        public string Id => "ctrl:test";
        public string ChipName => "NCT6796D-R";
        public int WriteCount { get; private set; }
        public bool ThrowOnWrite { get; init; }

        public IReadOnlyList<FanChannelInfo> DetectFans()
            => [new(0, "CPU Fan", FanRole.Cpu)];

        public Task<float> GetSpeedAsync(int fanIndex, CancellationToken cancellationToken = default)
            => Task.FromResult(1200f);

        public Task<FanTachReading> GetTachReadingAsync(int fanIndex, CancellationToken cancellationToken = default)
            => Task.FromResult(new FanTachReading(1200f, FanTachQuality.Valid));

        public Task<byte> GetDutyAsync(int fanIndex, CancellationToken cancellationToken = default)
            => Task.FromResult((byte)50);

        public Task SetDutyAsync(int fanIndex, byte dutyPercent, CancellationToken cancellationToken = default)
        {
            WriteCount++;
            if (ThrowOnWrite)
                throw new InvalidOperationException("Simulated PWM write failure");
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class CpuSensorProvider(float cpuTemperature) : ISensorProvider
    {
        public string Id => "sensor:test";

        public Task<IReadOnlyList<SensorReading>> ReadSensorsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<SensorReading>>([
                new SensorReading
                {
                    Identifier = "amdcpu/0/temperature/0",
                    Name = "Core (Tctl/Tdie)",
                    HardwareName = "AMD Ryzen 9 5900X",
                    Type = SensorType.Temperature,
                    Value = cpuTemperature,
                    IsValid = true
                }
            ]);
    }

    private sealed class StubTachService : IFanTachService
    {
        public void Refresh() { }
        public float? GetMotherboardRpm(string hardwareIdentifier, int tachIndex) => 1200f;
        public IReadOnlyList<GpuFanTachSnapshot> GpuFans => [];
        public IReadOnlyList<SuperIoFanTachSnapshot> MotherboardSnapshots =>
            [new("ctrl:test", "NCT6796D-R", [1200f])];
        public MotherboardFanProfile ActiveProfile => MotherboardFanProfiles.Resolve("ASRock X570 Steel Legend");
        public string? MotherboardName => "ASRock X570 Steel Legend";
    }

    private sealed class InMemoryProfilePersistence : IProfilePersistence
    {
        public Task<ProfileStoreData> LoadAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(ProfileConfigurationNormalizer.Normalize(new ProfileStoreData([], "Default", 0)));

        public Task SaveAsync(ProfileStoreData data, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class ThrowingSaveProfilePersistence : IProfilePersistence
    {
        public Task<ProfileStoreData> LoadAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(ProfileConfigurationNormalizer.Normalize(new ProfileStoreData([], "Default", 0)));

        public Task SaveAsync(ProfileStoreData data, CancellationToken cancellationToken = default)
            => Task.FromException(new InvalidOperationException("模拟保存失败"));
    }
}
