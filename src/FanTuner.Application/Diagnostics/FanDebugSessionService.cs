using FanTuner.Domain.Enums;

namespace FanTuner.Application.Diagnostics;

public sealed class FanDebugSessionService
{
    public const byte PumpMinimumDuty = 60;
    public static readonly TimeSpan IdentificationDuration = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan MaximumManualDuration = TimeSpan.FromSeconds(60);

    private readonly TimeProvider _timeProvider;
    private readonly object _gate = new();
    private FanDebugOverride? _activeOverride;
    private string? _lastEndReason;
    private bool _allowsDebug = true;

    public FanDebugSessionService(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public bool TryStartIdentification(
        string controllerId,
        int fanIndex,
        byte currentDuty,
        FanRole role,
        out string? error)
    {
        if (!CanStart(out error))
            return false;

        var target = (byte)Math.Min(100, currentDuty + 30);
        if (role == FanRole.Pump)
            target = Math.Max(target, PumpMinimumDuty);

        StartSession(controllerId, fanIndex, currentDuty, target, FanDebugSessionKind.Identification, IdentificationDuration);
        error = null;
        return true;
    }

    public bool TryStartManual(
        string controllerId,
        int fanIndex,
        byte targetDuty,
        FanRole role,
        TimeSpan requestedDuration,
        out string? error)
        => TryStartManual(
            controllerId,
            fanIndex,
            targetDuty,
            targetDuty,
            role,
            requestedDuration,
            out error);

    public bool TryStartManual(
        string controllerId,
        int fanIndex,
        byte currentDuty,
        byte targetDuty,
        FanRole role,
        TimeSpan requestedDuration,
        out string? error)
    {
        if (!CanStart(out error))
            return false;

        if (role == FanRole.Pump && targetDuty < PumpMinimumDuty)
        {
            error = "水泵手动调试不得低于 60%";
            return false;
        }

        var duration = requestedDuration <= TimeSpan.Zero
            ? MaximumManualDuration
            : requestedDuration > MaximumManualDuration
                ? MaximumManualDuration
                : requestedDuration;

        StartSession(controllerId, fanIndex, currentDuty, targetDuty, FanDebugSessionKind.Manual, duration);
        error = null;
        return true;
    }

    public FanDebugOverride? GetActiveOverride()
    {
        lock (_gate)
        {
            ExpireIfNeeded();
            return _activeOverride;
        }
    }

    public FanDebugSessionState GetState()
    {
        lock (_gate)
        {
            ExpireIfNeeded();
            return new FanDebugSessionState(_activeOverride, _lastEndReason);
        }
    }

    public void UpdateControlSafety(bool allowsDebug, string? cancellationReason = null)
    {
        lock (_gate)
        {
            _allowsDebug = allowsDebug;
            if (!allowsDebug && _activeOverride is not null)
            {
                _activeOverride = null;
                _lastEndReason = cancellationReason ?? "安全保护已接管，已恢复自动控制";
            }
        }
    }

    public void Cancel(string reason)
    {
        lock (_gate)
        {
            if (_activeOverride is null)
                return;

            _activeOverride = null;
            _lastEndReason = reason;
        }
    }

    private void StartSession(
        string controllerId,
        int fanIndex,
        byte baselineDuty,
        byte targetDuty,
        FanDebugSessionKind kind,
        TimeSpan duration)
    {
        var now = _timeProvider.GetUtcNow();
        lock (_gate)
        {
            _activeOverride = new FanDebugOverride(
                controllerId,
                fanIndex,
                baselineDuty,
                targetDuty,
                kind,
                now,
                now.Add(duration));
            _lastEndReason = null;
        }
    }

    private bool CanStart(out string? error)
    {
        lock (_gate)
        {
            ExpireIfNeeded();
            if (_allowsDebug)
            {
                error = null;
                return true;
            }

            error = "当前温度或控制状态不允许启动调试";
            return false;
        }
    }

    private void ExpireIfNeeded()
    {
        if (_activeOverride is not null && _timeProvider.GetUtcNow() >= _activeOverride.ExpiresAt)
        {
            _activeOverride = null;
            _lastEndReason = "调试时间已结束，已恢复自动控制";
        }
    }
}
