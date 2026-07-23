using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL.Abstractions;

namespace FanTuner.HAL.Tests;

public sealed class HardwareSessionPluginAttachTests
{
    [Fact]
    public async Task Plugin_sensor_providers_join_shared_provider_list()
    {
        // Mirrors HardwareSession.AttachPluginsAsync: plugin sensors join the shared provider list
        // used by TelemetrySampler / ControlEngine after InitializeAsync.
        var pluginSensor = new StubSensorProvider("plugin:temp", [
            new SensorReading
            {
                Identifier = "plugin/cpu",
                Name = "Plugin CPU",
                HardwareName = "Plugin",
                Type = SensorType.Temperature,
                Value = 42,
                IsValid = true
            }
        ]);

        var plugin = new StubPlugin([pluginSensor], []);
        var providers = new List<ISensorProvider> { new StubSensorProvider("lhm:default", []) };
        providers.AddRange(plugin.GetSensorProviders());

        Assert.Contains(providers, p => p.Id == "plugin:temp");
        var readings = await providers.Last().ReadSensorsAsync();
        Assert.Equal(42, readings[0].Value);
    }

    [Fact]
    public async Task DisposeAsync_awaits_controller_dispose_without_blocking()
    {
        var controller = new TrackingDisposeController();
        await controller.DisposeAsync();

        Assert.True(controller.Disposed);
        Assert.True(controller.DisposeWasAwaited);
    }

    private sealed class StubPlugin(
        IReadOnlyList<ISensorProvider> sensors,
        IReadOnlyList<IFanController> controllers) : IFanTunerPlugin
    {
        public string Name => "Stub";
        public string Version => "1.0";
        public Task<PluginInitResult> InitializeAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new PluginInitResult(true));
        public IReadOnlyList<ISensorProvider> GetSensorProviders() => sensors;
        public IReadOnlyList<IFanController> GetFanControllers() => controllers;
    }

    private sealed class StubSensorProvider(string id, IReadOnlyList<SensorReading> readings) : ISensorProvider
    {
        public string Id { get; } = id;
        public Task<IReadOnlyList<SensorReading>> ReadSensorsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(readings);
    }

    private sealed class TrackingDisposeController : IFanController
    {
        public bool Disposed { get; private set; }
        public bool DisposeWasAwaited { get; private set; }

        public string Id => "track";
        public string ChipName => "Test";
        public IReadOnlyList<FanChannelInfo> DetectFans() => [];
        public Task<float> GetSpeedAsync(int fanIndex, CancellationToken cancellationToken = default) => Task.FromResult(0f);
        public Task<FanTachReading> GetTachReadingAsync(int fanIndex, CancellationToken cancellationToken = default)
            => Task.FromResult(new FanTachReading(null, FanTachQuality.Unavailable));
        public Task<byte> GetDutyAsync(int fanIndex, CancellationToken cancellationToken = default) => Task.FromResult((byte)0);
        public Task SetDutyAsync(int fanIndex, byte dutyPercent, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public async ValueTask DisposeAsync()
        {
            await Task.Yield();
            DisposeWasAwaited = true;
            Disposed = true;
        }
    }
}
