using FanTuner.Application.Policies;
using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL;
using FanTuner.HAL.Abstractions;
using FanTuner.HAL.Profiles;
using FanTuner.HAL.Tach;

namespace FanTuner.Application.Tests;

public sealed class HardwareCapabilityEvaluatorTests
{
    [Fact]
    public void Evaluate_without_controller_or_tach_evidence_reports_read_and_write_unavailable()
    {
        var capability = new HardwareCapabilityEvaluator().Evaluate(new StubHardwareSession([]));

        Assert.Equal(HardwareMappingTier.Verified, capability.MappingTier);
        Assert.False(capability.CanWriteFanPwm);
        Assert.False(capability.CanReadFanRpm);
        Assert.False(capability.UsesReflectionForTach);
    }

    [Fact]
    public void Build_adds_actionable_warnings_when_read_or_write_capability_is_missing()
    {
        var capability = new HardwareCapability(
            HardwareMappingTier.Verified,
            "ASRock X570 Steel Legend",
            null,
            CanWriteFanPwm: false,
            CanReadFanRpm: false,
            UsesReflectionForTach: false,
            RequiresAdministrator: true,
            Summary: "已验证主板，但控制驱动不可用");
        var snapshot = new TelemetrySnapshot(
            [],
            new CpuTemperatureSnapshot(55f, "CCD"),
            [],
            [],
            DateTimeOffset.UtcNow);

        var result = new SafetyDiagnosticsBuilder(new PumpSafetyPolicy())
            .Build(snapshot, SafetyState.Normal, capability);

        Assert.Contains(result.Alerts, a => a.Message.Contains("PWM", StringComparison.Ordinal));
        Assert.Contains(result.Alerts, a => a.Message.Contains("转速", StringComparison.Ordinal));
    }

    private sealed class StubHardwareSession : IHardwareSession
    {
        public StubHardwareSession(IReadOnlyList<SuperIoFanTachSnapshot> snapshots)
        {
            FanTachService = new StubTachService(snapshots);
        }

        public IReadOnlyList<IFanController> FanControllers => [];
        public IReadOnlyList<ISensorProvider> SensorProviders => [];
        public IFanTachService FanTachService { get; }
        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class StubTachService : IFanTachService
    {
        public StubTachService(IReadOnlyList<SuperIoFanTachSnapshot> snapshots)
        {
            MotherboardSnapshots = snapshots;
        }

        public void Refresh() { }
        public float? GetMotherboardRpm(string hardwareIdentifier, int tachIndex) => null;
        public IReadOnlyList<GpuFanTachSnapshot> GpuFans => [];
        public IReadOnlyList<SuperIoFanTachSnapshot> MotherboardSnapshots { get; }
        public MotherboardFanProfile ActiveProfile => MotherboardFanProfiles.Resolve("ASRock X570 Steel Legend");
        public string? MotherboardName => "ASRock X570 Steel Legend";
    }
}
