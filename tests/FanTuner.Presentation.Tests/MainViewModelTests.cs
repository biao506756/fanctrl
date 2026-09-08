using FanTuner.Application;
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
using FanTuner.Presentation.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
using System.Collections.Specialized;

namespace FanTuner.Presentation.Tests;

public sealed partial class MainViewModelTests
{
    [Fact]
    public async Task Switching_to_a_new_smart_profile_populates_its_channel_list()
    {
        var profileManager = new ProfileManager(new InMemoryProfilePersistence());
        await profileManager.InitializeAsync();
        Assert.True(profileManager.TryCreateProfile("智能自动", ProfilePresetKind.Smart, out _));

        var engine = CreateEngine(profileManager);
        try
        {
            var history = new TelemetryHistoryBuffer();
            var viewModel = new MainViewModel(
                engine,
                profileManager,
                new HistoryViewModel(history),
                new FanDebugPanelViewModel(new FanDebugSessionService()));
            await viewModel.PrepareAsync();
            Assert.Single(viewModel.Channels);

            var channelAdded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            viewModel.Channels.CollectionChanged += (_, args) =>
            {
                if (args.Action == NotifyCollectionChangedAction.Add)
                    channelAdded.TrySetResult();
            };

            viewModel.SelectedProfileName = "智能自动";
            await channelAdded.Task.WaitAsync(TimeSpan.FromMilliseconds(500));

            Assert.Single(viewModel.Channels);
            Assert.Equal("ctrl:test:0", viewModel.Channels[0].ChannelId);
        }
        finally
        {
            await engine.DisposeAsync();
        }
    }

    private static ControlEngine CreateEngine(ProfileManager profileManager)
    {
        var session = new SingleFanHardwareSession();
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
            NullLogger<ControlEngine>.Instance);
    }

    private sealed class SingleFanHardwareSession : IHardwareSession
    {
        public IReadOnlyList<IFanController> FanControllers { get; } = [new SingleFanController()];
        public IReadOnlyList<ISensorProvider> SensorProviders { get; } = [];
        public IFanTachService FanTachService { get; } = new StubTachService();

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class SingleFanController : IFanController
    {
        public string Id => "ctrl:test";
        public string ChipName => "NCT6796D-R";

        public IReadOnlyList<FanChannelInfo> DetectFans() => [new(0, "CPU Fan", FanRole.Cpu)];
        public Task<float> GetSpeedAsync(int fanIndex, CancellationToken cancellationToken = default) => Task.FromResult(1200f);
        public Task<FanTachReading> GetTachReadingAsync(int fanIndex, CancellationToken cancellationToken = default)
            => Task.FromResult(new FanTachReading(1200f, FanTachQuality.Valid));
        public Task<byte> GetDutyAsync(int fanIndex, CancellationToken cancellationToken = default) => Task.FromResult((byte)50);
        public Task SetDutyAsync(int fanIndex, byte dutyPercent, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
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
        private ProfileStoreData _data = ProfileConfigurationNormalizer.Normalize(new ProfileStoreData([], "Default", 0));

        public Task<ProfileStoreData> LoadAsync(CancellationToken cancellationToken = default) => Task.FromResult(_data);

        public Task SaveAsync(ProfileStoreData data, CancellationToken cancellationToken = default)
        {
            _data = data;
            return Task.CompletedTask;
        }
    }
}
