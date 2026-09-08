using FanTuner.Application;
using FanTuner.Application.Profiles;
using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Tests;

public sealed class ProfileManagerTests
{
    [Fact]
    public async Task TryCreateProfile_adds_unique_profile()
    {
        var manager = new ProfileManager(new InMemoryProfilePersistence());
        await manager.InitializeAsync();

        Assert.True(manager.TryCreateProfile("静音", ProfilePresetKind.Quiet, out _));
        Assert.Equal(2, manager.Profiles.Count);
        Assert.Contains(manager.Profiles, p => p.Name == "静音");
    }

    [Fact]
    public async Task TryCreateAutoProfile_copies_the_active_pump_policy()
    {
        var manager = new ProfileManager(new InMemoryProfilePersistence());
        await manager.InitializeAsync();
        manager.UpdateChannelPolicy(new FanChannelPolicy
        {
            ChannelId = "nuvoton:1",
            DisplayName = "水泵",
            Role = FanRole.Pump,
            Mode = ControlMode.Manual,
            ManualDuty = 82,
            MinimumDuty = 65,
            MaximumDuty = 100
        });

        Assert.True(manager.TryCreateProfile("智能", ProfilePresetKind.Balanced, out _));

        var created = Assert.Single(manager.Profiles.Where(profile => profile.Name == "智能"));
        var pump = Assert.Single(created.ChannelPolicies);
        Assert.Equal(FanRole.Pump, pump.Role);
        Assert.Equal((byte)82, pump.ManualDuty);
        Assert.Equal((byte)65, pump.MinimumDuty);
    }

    [Fact]
    public async Task TryDuplicateProfile_copies_active_profile()
    {
        var manager = new ProfileManager(new InMemoryProfilePersistence());
        await manager.InitializeAsync();

        Assert.True(manager.TryDuplicateProfile("Default", "Default 副本", out _));
        Assert.Equal(2, manager.Profiles.Count);
        Assert.NotSame(manager.GetActiveProfile(), manager.Profiles[1]);
    }

    [Fact]
    public async Task TryRemoveProfile_keeps_at_least_one()
    {
        var manager = new ProfileManager(new InMemoryProfilePersistence());
        await manager.InitializeAsync();

        Assert.False(manager.TryRemoveProfile("Default", out var error));
        Assert.NotNull(error);
    }

    [Fact]
    public void TryImportProfile_round_trips_json()
    {
        var manager = new ProfileManager(new InMemoryProfilePersistence());
        var json = manager.ExportProfile("Default");

        Assert.True(manager.TryImportProfile(json, out _));
        Assert.Equal(2, manager.Profiles.Count);
    }

    private sealed class InMemoryProfilePersistence : IProfilePersistence
    {
        private ProfileStoreData _data = ProfileConfigurationNormalizer.Normalize(new ProfileStoreData([], "Default", 0));

        public Task<ProfileStoreData> LoadAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(_data);

        public Task SaveAsync(ProfileStoreData data, CancellationToken cancellationToken = default)
        {
            _data = data;
            return Task.CompletedTask;
        }
    }
}
