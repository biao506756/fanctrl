using FanTuner.Application.ControlLoop;
using FanTuner.Application.Policies;
using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL;
using FanTuner.HAL.Abstractions;
using FanTuner.HAL.Profiles;
using FanTuner.HAL.Tach;
using Microsoft.Extensions.Logging.Abstractions;

namespace FanTuner.Application.Tests;

public sealed class FanActuatorTests
{
    [Fact]
    public async Task ApplyAsync_consecutive_failures_suspend_control()
    {
        var failing = new FailingFanController(failuresBeforeSuccess: int.MaxValue);
        var session = new FakeHardwareSession([failing]);
        var actuator = new FanActuator(session, NullLogger<FanActuator>.Instance);

        var fan = new FanTelemetry("fail", 0, "F1", "CPU", 40, 1000, 40, "Valid", true, false, false, FanRole.Cpu);
        var snapshot = new TelemetrySnapshot([], new CpuTemperatureSnapshot(55, "CCD"), [fan], [], DateTimeOffset.UtcNow);

        for (var i = 0; i < SafetyPolicy.MaxConsecutiveWriteFailures; i++)
        {
            var plan = new FanControlPlan(
                [new FanControlTarget("fail", 0, 70, ControlDutyReason.Manual, true)],
                ControlMode.Manual,
                SafetyState.Normal,
                null);

            await actuator.ApplyAsync(plan, snapshot);
        }

        Assert.True(actuator.IsControlSuspended);
    }

    [Fact]
    public async Task ApplyAsync_success_resets_failure_counter()
    {
        var controller = new FailingFanController(failuresBeforeSuccess: 2);
        var session = new FakeHardwareSession([controller]);
        var actuator = new FanActuator(session, NullLogger<FanActuator>.Instance);

        var fan = new FanTelemetry("fail", 0, "F1", "CPU", 40, 1000, 40, "Valid", true, false, false, FanRole.Cpu);
        var snapshot = new TelemetrySnapshot([], new CpuTemperatureSnapshot(55, "CCD"), [fan], [], DateTimeOffset.UtcNow);
        var plan = new FanControlPlan(
            [new FanControlTarget("fail", 0, 70, ControlDutyReason.Manual, true)],
            ControlMode.Manual,
            SafetyState.Normal,
            null);

        await actuator.ApplyAsync(plan, snapshot);
        await actuator.ApplyAsync(plan, snapshot);
        var result = await actuator.ApplyAsync(plan, snapshot);

        Assert.False(actuator.IsControlSuspended);
        Assert.True(result.Channels[0].WriteSucceeded);
    }

    private sealed class FakeHardwareSession : IHardwareSession
    {
        public FakeHardwareSession(IReadOnlyList<IFanController> controllers)
        {
            FanControllers = controllers;
            SensorProviders = [];
            LoadedPlugins = [];
            FanTachService = new NoOpFanTachService();
        }

        public bool IsInitialized => true;
        public bool IsControlAvailable => true;
        public IReadOnlyList<IFanController> FanControllers { get; }
        public IReadOnlyList<ISensorProvider> SensorProviders { get; }
        public IReadOnlyList<IFanTunerPlugin> LoadedPlugins { get; }
        public IFanTachService FanTachService { get; }

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class NoOpFanTachService : IFanTachService
    {
        public MotherboardFanProfile ActiveProfile { get; } =
            MotherboardFanProfiles.Resolve(null);

        public string? MotherboardName { get; } = "Test Board";

        public IReadOnlyList<GpuFanTachSnapshot> GpuFans { get; } = [];
        public IReadOnlyList<SuperIoFanTachSnapshot> MotherboardSnapshots { get; } = [];
        public BoardProfile? ResolvedBoardProfile { get; }
        public void Refresh() { }
        public float? GetMotherboardRpm(string hardwareIdentifier, int tachIndex) => null;
    }

    private sealed class FailingFanController : IFanController
    {
        private readonly int _failuresBeforeSuccess;
        private int _attempts;

        public FailingFanController(int failuresBeforeSuccess)
        {
            _failuresBeforeSuccess = failuresBeforeSuccess;
        }

        public string Id => "fail";
        public string ChipName => "Test";

        public IReadOnlyList<FanChannelInfo> DetectFans() =>
            [new FanChannelInfo(0, "Fan #1")];

        public Task<float> GetSpeedAsync(int fanIndex, CancellationToken cancellationToken = default)
            => Task.FromResult(1000f);

        public Task<FanTachReading> GetTachReadingAsync(int fanIndex, CancellationToken cancellationToken = default)
            => Task.FromResult(new FanTachReading(1000, FanTachQuality.Valid));

        public Task<byte> GetDutyAsync(int fanIndex, CancellationToken cancellationToken = default)
            => Task.FromResult((byte)50);

        public Task SetDutyAsync(int fanIndex, byte dutyPercent, CancellationToken cancellationToken = default)
        {
            _attempts++;
            if (_attempts <= _failuresBeforeSuccess)
                throw new InvalidOperationException("simulated write failure");

            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
