using FanTuner.Application.Policies;
using FanTuner.Domain.ValueObjects;
using FanTuner.HAL;
using FanTuner.HAL.Abstractions;
using Microsoft.Extensions.Logging;

namespace FanTuner.Application.ControlLoop;

public sealed class FanActuator
{
    private readonly IHardwareSession _hardwareSession;
    private readonly ILogger<FanActuator> _logger;
    private readonly Dictionary<string, int> _consecutiveFailures = new(StringComparer.OrdinalIgnoreCase);

    public FanActuator(IHardwareSession hardwareSession, ILogger<FanActuator> logger)
    {
        _hardwareSession = hardwareSession;
        _logger = logger;
    }

    public bool IsControlSuspended { get; private set; }

    public async Task<ActuatorResult> ApplyAsync(
        FanControlPlan plan,
        TelemetrySnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        if (plan.Safety == Domain.Enums.SafetyState.ControlSuspended)
        {
            return BuildResultFromSnapshot(snapshot, suspended: true);
        }

        var channelResults = new List<ActuatorChannelResult>();
        var anyFailure = false;

        foreach (var target in plan.Targets)
        {
            var fan = snapshot.Fans.FirstOrDefault(f =>
                f.ControllerId == target.ControllerId && f.Index == target.FanIndex);

            if (fan is null)
                continue;

            var key = ChannelKey(target.ControllerId, target.FanIndex);
            var controller = _hardwareSession.FanControllers.FirstOrDefault(c => c.Id == target.ControllerId);

            if (controller is null || !target.ShouldWrite)
            {
                channelResults.Add(new ActuatorChannelResult(
                    target.ControllerId,
                    target.FanIndex,
                    WriteSucceeded: true,
                    fan.CurrentDuty,
                    fan.CurrentSpeed,
                    fan.TachQuality,
                    _consecutiveFailures.GetValueOrDefault(key)));
                continue;
            }

            var writeOk = true;
            try
            {
                await controller.SetDutyAsync(target.FanIndex, target.TargetDuty, cancellationToken);
            }
            catch (Exception ex)
            {
                writeOk = false;
                anyFailure = true;
                _logger.LogWarning(ex, "Failed to set duty for {Controller} fan {Index}", target.ControllerId, target.FanIndex);
            }

            byte appliedDuty = fan.CurrentDuty;
            float speed = fan.CurrentSpeed;
            string quality = fan.TachQuality;

            if (writeOk)
            {
                _consecutiveFailures[key] = 0;
                appliedDuty = await controller.GetDutyAsync(target.FanIndex, cancellationToken);
                var tach = await controller.GetTachReadingAsync(target.FanIndex, cancellationToken);
                speed = tach.Rpm ?? 0;
                quality = tach.Quality.ToString();
            }
            else
            {
                var failures = _consecutiveFailures.GetValueOrDefault(key) + 1;
                _consecutiveFailures[key] = failures;
            }

            channelResults.Add(new ActuatorChannelResult(
                target.ControllerId,
                target.FanIndex,
                writeOk,
                appliedDuty,
                speed,
                quality,
                _consecutiveFailures.GetValueOrDefault(key)));
        }

        foreach (var gpuFan in snapshot.Fans.Where(f => f.IsGpu))
        {
            channelResults.Add(new ActuatorChannelResult(
                gpuFan.ControllerId,
                gpuFan.Index,
                WriteSucceeded: true,
                gpuFan.CurrentDuty,
                gpuFan.CurrentSpeed,
                gpuFan.TachQuality,
                0));
        }

        IsControlSuspended = _consecutiveFailures.Values.Any(f => f >= SafetyPolicy.MaxConsecutiveWriteFailures);

        if (anyFailure && !IsControlSuspended)
        {
            // partial failure tracked per channel; suspended is global threshold
        }

        return new ActuatorResult(channelResults, IsControlSuspended);
    }

    public async Task ApplyExitFallbackAsync(
        FanControlPlan plan,
        CancellationToken cancellationToken = default)
    {
        foreach (var target in plan.Targets.Where(t => t.ShouldWrite))
        {
            var controller = _hardwareSession.FanControllers.FirstOrDefault(c => c.Id == target.ControllerId);
            if (controller is null)
                continue;

            try
            {
                await controller.SetDutyAsync(target.FanIndex, target.TargetDuty, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Exit fallback failed for {Controller} fan {Index}", target.ControllerId, target.FanIndex);
            }
        }
    }

    public void ResetSuspension() => IsControlSuspended = false;

    private ActuatorResult BuildResultFromSnapshot(TelemetrySnapshot snapshot, bool suspended)
    {
        var channels = snapshot.Fans.Select(f => new ActuatorChannelResult(
            f.ControllerId,
            f.Index,
            WriteSucceeded: true,
            f.CurrentDuty,
            f.CurrentSpeed,
            f.TachQuality,
            _consecutiveFailures.GetValueOrDefault(ChannelKey(f.ControllerId, f.Index)))).ToList();

        return new ActuatorResult(channels, suspended);
    }

    private static string ChannelKey(string controllerId, int fanIndex) => $"{controllerId}:{fanIndex}";
}
