using FanTuner.Application.Profiles;
using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Tests;

public sealed class ProfilePersistenceReliabilityTests
{
    [Fact]
    public void Legacy_global_controls_do_not_overwrite_independent_channel_settings()
    {
        var manager = new ProfileManager(new RecordingPersistence());
        manager.UpdateChannelPolicy(new FanChannelPolicy
        {
            ChannelId = "test:0", Mode = ControlMode.Curve,
            ManualDuty = 43, Curve = new FanCurve { CurvePoints = [new(30, 37), new(90, 100)] }
        });

        manager.UpdateManualDuty(90);
        manager.UpdateMode(ControlMode.Manual);

        var channel = manager.GetChannelPolicy("test:0")!;
        Assert.Equal(ControlMode.Curve, channel.Mode);
        Assert.Equal((byte)43, channel.ManualDuty);
        Assert.Equal(37, channel.Curve.CurvePoints[0].DutyPercent);
    }

    [Fact]
    public async Task Persistence_receives_an_immutable_snapshot_of_live_profiles()
    {
        var persistence = new RecordingPersistence();
        var manager = new ProfileManager(persistence);
        await manager.PersistAsync();

        manager.UpdateManualDuty(90);

        Assert.Equal((byte)50, persistence.Saved!.Profiles[0].ManualDuty);
    }

    private sealed class RecordingPersistence : IProfilePersistence
    {
        public ProfileStoreData? Saved { get; private set; }
        public Task<ProfileStoreData> LoadAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new ProfileStoreData([], "Default", 0));
        public Task SaveAsync(ProfileStoreData data, CancellationToken cancellationToken = default)
        { Saved = data; return Task.CompletedTask; }
    }
}
