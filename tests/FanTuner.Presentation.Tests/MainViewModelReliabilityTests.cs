using FanTuner.Application;
using FanTuner.Application.Diagnostics;
using FanTuner.Application.History;
using FanTuner.Application.Profiles;
using FanTuner.Domain.Enums;
using FanTuner.Domain.ValueObjects;
using FanTuner.Presentation.ViewModels;

namespace FanTuner.Presentation.Tests;

public sealed partial class MainViewModelTests
{
    [Fact]
    public async Task Telemetry_display_uses_actual_control_source_and_prioritizes_critical_alerts()
    {
        var manager = new ProfileManager(new InMemoryProfilePersistence());
        await using var engine = CreateEngine(manager);
        var vm = CreateViewModel(engine, manager);
        await vm.PrepareAsync();
        var state = new ControlEngineState(engine.Zones, [], DateTimeOffset.UtcNow,
            Alerts: [new(SafetyAlertSeverity.Critical, "水泵转速异常")],
            ControlTargets: [new("ctrl:test", 0, 63, ControlDutyReason.LoadPreCooling, true, 71, "CPU/GPU 最高温")]);

        vm.ApplyTelemetryState(state);

        Assert.Equal("水泵转速异常", vm.CoolingStatusText);
        Assert.Contains("CPU/GPU 最高温 71°C", vm.Channels[0].CurvePreviewText);
        Assert.Contains("目标 PWM 63%", vm.Channels[0].CurvePreviewText);
        Assert.Equal("不可用", vm.CpuLoadDisplay);
        Assert.Equal("不可用", vm.GpuMemoryDisplay);
        Assert.Empty(vm.CpuLoadHistory);
    }

    [Fact]
    public async Task Invalid_curve_does_not_apply_other_edited_fields_to_running_policy()
    {
        var manager = new ProfileManager(new InMemoryProfilePersistence());
        manager.UpdateChannelPolicy(Channel("ctrl:test:0", 40));
        await using var engine = CreateEngine(manager);
        var vm = CreateViewModel(engine, manager);
        await vm.PrepareAsync();
        var original = manager.ExportProfile("Default");
        vm.SelectedChannel!.DisplayName = "不应应用";
        vm.SelectedChannel.EditingCurve!.CurvePoints = [new(30, 80), new(30, 90)];
        vm.NotifyChannelCurveChanged();

        await vm.ApplySelectedChannelCommand.ExecuteAsync(null);

        Assert.Equal(original, manager.ExportProfile("Default"));
        Assert.True(vm.SelectedChannel.IsDirty);
        Assert.True(vm.SelectedChannel.HasCurveValidationError);
    }

    [Fact]
    public async Task Failed_channel_save_stays_dirty_and_successful_retry_cleans_it()
    {
        var persistence = new ControllablePersistence { Fail = true };
        var manager = new ProfileManager(persistence);
        await using var engine = CreateEngine(manager);
        var vm = CreateViewModel(engine, manager);
        await vm.PrepareAsync();
        vm.SelectedChannel!.DisplayName = "已应用的名称";

        await vm.ApplySelectedChannelCommand.ExecuteAsync(null);

        Assert.True(vm.SelectedChannel.IsDirty);
        Assert.True(vm.HasPreferenceSaveError);
        Assert.Contains("保存失败", vm.SelectedChannel.SaveStatusText);
        Assert.Equal("已应用的名称", manager.GetChannelPolicy(vm.SelectedChannel.ChannelId)!.DisplayName);
        persistence.Fail = false;
        await vm.RetrySavePreferencesCommand.ExecuteAsync(null);
        Assert.False(vm.SelectedChannel.IsDirty);
        Assert.False(vm.HasPreferenceSaveError);
        Assert.Equal("已应用的名称", persistence.Saved!.Profiles[0].ChannelPolicies[0].DisplayName);
    }

    [Fact]
    public async Task Edits_made_while_a_save_is_running_are_not_marked_clean()
    {
        var persistence = new ControllablePersistence { ReleaseSave = new TaskCompletionSource() };
        var manager = new ProfileManager(persistence);
        await using var engine = CreateEngine(manager);
        var vm = CreateViewModel(engine, manager);
        await vm.PrepareAsync();
        vm.SelectedChannel!.DisplayName = "已应用";
        var save = vm.ApplySelectedChannelCommand.ExecuteAsync(null);
        await persistence.SaveStarted.Task;

        vm.SelectedChannel.DisplayName = "更新的草稿";
        persistence.ReleaseSave.SetResult();
        await save;

        Assert.True(vm.SelectedChannel.IsDirty);
        Assert.Equal("更新的草稿", vm.SelectedChannel.DisplayName);
        Assert.Equal("已应用", persistence.Saved!.Profiles[0].ChannelPolicies[0].DisplayName);
    }

    [Fact]
    public async Task Dragging_preference_changes_runtime_immediately_and_flush_saves_only_the_last_value()
    {
        var persistence = new ControllablePersistence();
        var manager = new ProfileManager(persistence);
        await using var engine = CreateEngine(manager);
        var vm = CreateViewModel(engine, manager);
        for (var value = 0; value <= 90; value++) vm.CoolingPreference = value;

        Assert.Equal(90, manager.GetActiveProfile().CoolingPreference);
        Assert.Equal(0, persistence.SaveCount);
        await vm.FlushPendingPreferencesAsync();
        Assert.Equal(1, persistence.SaveCount);
        Assert.Equal(90, persistence.Saved!.Profiles[0].CoolingPreference);

        var restored = new ProfileManager(persistence);
        await restored.InitializeAsync();
        Assert.Equal(90, restored.GetActiveProfile().CoolingPreference);
    }

    [Fact]
    public async Task Pump_editor_displays_normalized_values_after_applying()
    {
        var manager = new ProfileManager(new InMemoryProfilePersistence());
        var pump = Channel("ctrl:test:1", 70);
        pump.Role = FanRole.Pump;
        manager.UpdateChannelPolicy(pump);
        await using var engine = CreateEngine(manager);
        var vm = CreateViewModel(engine, manager);
        await vm.PrepareAsync();
        vm.SelectedChannel = vm.Channels.Single(channel => channel.IsPump);
        Assert.Single(vm.SelectedChannel.ModeOptions);
        Assert.Equal(ControlMode.Manual, vm.SelectedChannel.ModeOptions[0].Mode);
        vm.SelectedChannel.MinimumDuty = 20;
        vm.SelectedChannel.ManualDuty = 35;

        await vm.ApplySelectedChannelCommand.ExecuteAsync(null);

        Assert.Equal((byte)60, vm.SelectedChannel.MinimumDuty);
        Assert.Equal((byte)60, vm.SelectedChannel.ManualDuty);
        Assert.Equal(60, vm.SelectedChannel.ManualDutyMinimum);
        Assert.False(vm.SelectedChannel.IsDirty);
    }

    [Fact]
    public async Task Loading_a_profile_does_not_change_its_control_mode_or_channel_curve()
    {
        var manager = new ProfileManager(new InMemoryProfilePersistence());
        manager.GetActiveProfile().ManualDuty = 37;
        manager.UpdateChannelPolicy(Channel("ctrl:test:0", 71));
        await using var engine = CreateEngine(manager);
        var vm = CreateViewModel(engine, manager);

        await vm.PrepareAsync();

        Assert.Equal(ControlMode.Curve, manager.GetActiveProfile().Mode);
        Assert.Equal(ControlMode.Curve, manager.GetChannelPolicy("ctrl:test:0")!.Mode);
        Assert.Equal(71, manager.GetChannelPolicy("ctrl:test:0")!.Curve.CurvePoints[0].DutyPercent);
    }

    [Fact]
    public async Task Switching_between_channels_preserves_unapplied_drafts()
    {
        var manager = new ProfileManager(new InMemoryProfilePersistence());
        manager.UpdateChannelPolicy(Channel("ctrl:test:0", 40));
        manager.UpdateChannelPolicy(Channel("ctrl:test:1", 50));
        await using var engine = CreateEngine(manager);
        var vm = CreateViewModel(engine, manager);
        await vm.PrepareAsync();
        var first = vm.Channels[0];
        first.DisplayName = "我的草稿";

        vm.SelectedChannel = vm.Channels[1];
        vm.SelectedChannel = first;

        Assert.Equal("我的草稿", first.DisplayName);
        Assert.True(first.IsDirty);
        Assert.NotEqual("我的草稿", manager.GetChannelPolicy(first.ChannelId)!.DisplayName);
    }

    private static MainViewModel CreateViewModel(ControlEngine engine, ProfileManager manager)
        => new(engine, manager, new HistoryViewModel(new TelemetryHistoryBuffer()),
            new FanDebugPanelViewModel(new FanDebugSessionService()));

    private static FanChannelPolicy Channel(string id, byte duty) => new()
    {
        ChannelId = id,
        DisplayName = id,
        Role = FanRole.Cpu,
        Curve = new FanCurve { CurvePoints = [new(30, duty), new(90, 100)] }
    };

    private sealed class ControllablePersistence : IProfilePersistence
    {
        public bool Fail { get; set; }
        public int SaveCount { get; private set; }
        public ProfileStoreData? Saved { get; private set; }
        public TaskCompletionSource SaveStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource? ReleaseSave { get; init; }
        public Task<ProfileStoreData> LoadAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(Saved ?? new ProfileStoreData([], "Default", 0));
        public async Task SaveAsync(ProfileStoreData data, CancellationToken cancellationToken = default)
        {
            SaveCount++;
            SaveStarted.TrySetResult();
            if (ReleaseSave is not null) await ReleaseSave.Task;
            if (Fail) throw new System.IO.IOException("simulated storage failure");
            Saved = data;
        }
    }
}
