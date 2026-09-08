using FanTuner.Application.Diagnostics;
using FanTuner.Domain.Entities;
using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL;
using FanTuner.HAL.Abstractions;
using FanTuner.HAL.Profiles;
using FanTuner.HAL.Tach;

namespace FanTuner.Application.Tests;

public sealed class HardwareDiagnosticsBuilderTests
{
    [Fact]
    public void Build_uses_verified_pwm_to_tach_mapping_and_excludes_gpu_fans()
    {
        var zone = new ThermalZone
        {
            Name = "System",
            Fans =
            [
                new Fan
                {
                    Index = 2,
                    Name = "Fan #3",
                    DisplayName = "南桥风扇",
                    ControllerId = "ctrl:mb",
                    IsControllable = true,
                    Role = FanRole.Chipset
                },
                new Fan
                {
                    Index = 7,
                    Name = "GPU Fan",
                    DisplayName = "显卡风扇",
                    ControllerId = "gpu:0",
                    IsControllable = false,
                    IsGpu = true,
                    Role = FanRole.Gpu
                }
            ]
        };
        var state = new ControlEngineState([zone], [], DateTimeOffset.UtcNow);

        var result = new HardwareDiagnosticsBuilder().Build(
            state,
            new StubHardwareSession(),
            capability: null);

        var channel = Assert.Single(result.Channels);
        Assert.Equal(2, channel.PwmIndex);
        Assert.Equal(5, channel.TachIndex);
        Assert.Equal("南桥风扇", channel.DisplayName);
        Assert.True(channel.IsVerified);
    }

    private sealed class StubHardwareSession : IHardwareSession
    {
        public IReadOnlyList<IFanController> FanControllers => [];
        public IReadOnlyList<ISensorProvider> SensorProviders => [];
        public IFanTachService FanTachService { get; } = new StubTachService();
        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class StubTachService : IFanTachService
    {
        public void Refresh() { }
        public float? GetMotherboardRpm(string hardwareIdentifier, int tachIndex) => null;
        public IReadOnlyList<GpuFanTachSnapshot> GpuFans => [];
        public IReadOnlyList<SuperIoFanTachSnapshot> MotherboardSnapshots => [];
        public MotherboardFanProfile ActiveProfile => MotherboardFanProfiles.Resolve("ASRock X570 Steel Legend");
        public string? MotherboardName => "ASRock X570 Steel Legend";
    }
}
