using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FanTuner.Application.Diagnostics;
using FanTuner.Domain.Enums;

namespace FanTuner.Presentation.ViewModels;

public sealed partial class FanDebugPanelViewModel : ObservableObject
{
    private readonly FanDebugSessionService _debugSessions;

    [ObservableProperty]
    private FanChannelViewModel? _selectedChannel;

    [ObservableProperty]
    private byte _manualDuty = 50;

    [ObservableProperty]
    private string _statusText = "选择一个主板风扇后，可短时识别或手动调试。";

    [ObservableProperty]
    private bool _isSessionActive;

    [ObservableProperty]
    private int _remainingSeconds;

    public bool HasSelectedChannel => SelectedChannel is not null;

    public FanDebugPanelViewModel(FanDebugSessionService debugSessions)
    {
        _debugSessions = debugSessions;
    }

    public void SetSelectedChannel(FanChannelViewModel? channel)
    {
        SelectedChannel = channel;
        if (channel is not null)
            ManualDuty = Math.Clamp(channel.CurrentDuty, channel.IsPump ? (byte)60 : (byte)20, (byte)100);

        OnPropertyChanged(nameof(HasSelectedChannel));
        Refresh();
    }

    public void Refresh()
    {
        var state = _debugSessions.GetState();
        IsSessionActive = state.ActiveOverride is not null;
        if (state.ActiveOverride is { } active)
        {
            var label = active.Kind == FanDebugSessionKind.Identification ? "一键识别" : "手动调试";
            RemainingSeconds = Math.Max(1, (int)Math.Ceiling((active.ExpiresAt - DateTimeOffset.UtcNow).TotalSeconds));
            StatusText = $"{label}进行中：{active.TargetDuty}% · 剩余约 {RemainingSeconds} 秒，随后自动恢复";
        }
        else if (!string.IsNullOrWhiteSpace(state.LastEndReason))
        {
            RemainingSeconds = 0;
            StatusText = state.LastEndReason;
        }
        else if (SelectedChannel is null)
        {
            RemainingSeconds = 0;
            StatusText = "选择一个主板风扇后，可短时识别或手动调试。";
        }
        else
        {
            RemainingSeconds = 0;
            StatusText = "一键识别会短时提高约 30%；手动调试最长 60 秒后自动恢复。";
        }
    }

    [RelayCommand]
    private void Identify()
    {
        if (!TryGetChannelAddress(out var controllerId, out var fanIndex, out var channel))
            return;

        if (!_debugSessions.TryStartIdentification(
                controllerId,
                fanIndex,
                channel.CurrentDuty,
                channel.Role,
                out var error))
        {
            StatusText = error ?? "无法启动一键识别";
            return;
        }

        Refresh();
    }

    [RelayCommand]
    private void StartManual()
    {
        if (!TryGetChannelAddress(out var controllerId, out var fanIndex, out var channel))
            return;

        if (!_debugSessions.TryStartManual(
                controllerId,
                fanIndex,
                channel.CurrentDuty,
                ManualDuty,
                channel.Role,
                FanDebugSessionService.MaximumManualDuration,
                out var error))
        {
            StatusText = error ?? "无法启动手动调试";
            return;
        }

        Refresh();
    }

    [RelayCommand]
    private void StopDebug()
    {
        _debugSessions.Cancel("用户已停止调试，已恢复自动控制");
        Refresh();
    }

    private bool TryGetChannelAddress(
        out string controllerId,
        out int fanIndex,
        out FanChannelViewModel channel)
    {
        channel = SelectedChannel!;
        controllerId = string.Empty;
        fanIndex = -1;

        if (channel is null)
        {
            StatusText = "请先选择一个可控主板风扇";
            return false;
        }

        var separator = channel.ChannelId.LastIndexOf(':');
        if (separator <= 0
            || !int.TryParse(channel.ChannelId[(separator + 1)..], out fanIndex))
        {
            StatusText = "该通道没有可用的控制地址，无法调试";
            return false;
        }

        controllerId = channel.ChannelId[..separator];
        return true;
    }
}
