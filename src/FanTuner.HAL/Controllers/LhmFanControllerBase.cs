using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.HAL.Abstractions;
using FanTuner.HAL.Profiles;
using FanTuner.HAL.Tach;
using LibreHardwareMonitor.Hardware;



namespace FanTuner.HAL.Controllers;



internal sealed record FanControlBinding(IControl Control, string Name, int PwmIndex);



internal static class LhmFanControlHelper

{

    public static IReadOnlyList<FanControlBinding> DiscoverBindings(IHardware hardware)

    {

        var controls = CollectControls(hardware).ToList();

        var bindings = new List<FanControlBinding>();



        for (var i = 0; i < controls.Count; i++)

        {

            var control = controls[i];

            var name = control.Sensor?.Name ?? $"Fan #{i + 1}";

            bindings.Add(new FanControlBinding(control, name, i));

        }



        return bindings;

    }



    private static IEnumerable<IControl> CollectControls(IHardware hardware)

    {

        foreach (var sensor in hardware.Sensors)

        {

            if (sensor.Control is not null)

                yield return sensor.Control;

        }



        foreach (var subHardware in hardware.SubHardware)

        {

            foreach (var control in CollectControls(subHardware))

                yield return control;

        }

    }

}



public abstract class LhmFanControllerBase : IFanController

{

    private readonly IHardware _hardware;

    private readonly IFanTachService _tachService;

    private readonly BoardProfile? _boardProfile;

    private readonly IReadOnlyList<FanControlBinding> _bindings;

    private readonly string _hardwareIdentifier;



    protected LhmFanControllerBase(

        IHardware hardware,

        string chipName,

        string idPrefix,

        IFanTachService tachService,
        BoardProfile? boardProfile = null)

    {

        _hardware = hardware;

        _tachService = tachService;

        _boardProfile = boardProfile;

        ChipName = chipName;

        Id = $"{idPrefix}:{hardware.Identifier}";

        _hardwareIdentifier = hardware.Identifier.ToString();

        _bindings = LhmFanControlHelper.DiscoverBindings(hardware);

    }


    /// <summary>
    /// Resolves the fan channel profile for a given PWM index. When a data-driven
    /// <see cref="BoardProfile"/> is available it takes priority (so the JSON mapping drives channel
    /// naming / role / tach); otherwise we fall back to the legacy <see cref="MotherboardFanProfiles"/>
    /// auto-detected for the board. Fail-safe: a null BoardProfile behaves exactly like before.
    /// </summary>
    private FanChannelProfile? ResolveChannel(int pwmIndex)
    {
        if (_boardProfile is not null)
        {
            var ch = _boardProfile.Channels.FirstOrDefault(c => c.PwmIndex == pwmIndex);
            if (ch is not null)
            {
                // P0-2：BoardProfile 通道的限幅 / 转速换算真正传下去（兑现 v0.4 数据驱动承诺）。
                // 注意：SensorId 此处刻意不消费 —— 温度源解析属应用层控制循环
                // （ControlPolicyEngine / TemperatureSourceResolver 的 TemperatureSourceMode.CustomSensor
                // + FanChannelPolicy.CustomSensorId），应由 Application 层在构建逐通道策略时读取
                // BoardProfile 通道的 SensorId。在 HAL 占空比 / 转速控制器里硬接会导致行为错位，
                // 故保持未接（TODO：应用层接入，避免强行乱接）。
                return new FanChannelProfile(
                    ch.PwmIndex,
                    ch.TachIndex,
                    ch.Name,
                    ch.Role,
                    MinDuty: ch.MinDuty,
                    MaxDuty: ch.MaxDuty,
                    RpmMultiplier: ch.RpmMultiplier);
            }
        }

        var legacy = _tachService.ActiveProfile;
        return MotherboardFanProfiles.FindByPwmIndex(legacy, pwmIndex);
    }


    public string Id { get; }

    public string ChipName { get; }



    public IReadOnlyList<FanChannelInfo> DetectFans()

    {

        return _bindings

            .Select(binding =>

            {

                var channel = ResolveChannel(binding.PwmIndex);

                var name = channel?.DisplayName ?? binding.Name;

                return new FanChannelInfo(binding.PwmIndex, name, channel?.Role ?? FanRole.Other);

            })

            .ToList();

    }



    public Task<float> GetSpeedAsync(int fanIndex, CancellationToken cancellationToken = default)

    {

        if (fanIndex < 0 || fanIndex >= _bindings.Count)

            return Task.FromResult(0f);



        var channel = ResolveChannel(fanIndex);

        var tachIndex = channel?.TachIndex ?? fanIndex;



        var rpm = _tachService.GetMotherboardRpm(_hardwareIdentifier, tachIndex);

        // P0-2：BoardProfile 通道的 RpmMultiplier 真正生效（解决转速换算）。
        if (rpm is { } value && channel?.RpmMultiplier is { } multiplier)
            rpm = value * (float)multiplier;

        return Task.FromResult(rpm ?? 0f);

    }



    public Task<FanTachReading> GetTachReadingAsync(int fanIndex, CancellationToken cancellationToken = default)

    {

        if (fanIndex < 0 || fanIndex >= _bindings.Count)

            return Task.FromResult(new FanTachReading(null, FanTachQuality.Unavailable));



        var channel = ResolveChannel(fanIndex);

        var tachIndex = channel?.TachIndex ?? fanIndex;



        var rpm = _tachService.GetMotherboardRpm(_hardwareIdentifier, tachIndex);

        var duty = _bindings[fanIndex].Control.SoftwareValue;

        var dutyByte = (byte)Math.Clamp((int)Math.Round(duty), 0, 100);

        var quality = FanSpeedValidator.Classify(rpm, dutyByte);



        return Task.FromResult(new FanTachReading(rpm, quality));

    }



    public Task<byte> GetDutyAsync(int fanIndex, CancellationToken cancellationToken = default)

    {

        if (fanIndex < 0 || fanIndex >= _bindings.Count)

            return Task.FromResult((byte)0);



        _hardware.Update();

        var value = _bindings[fanIndex].Control.SoftwareValue;

        return Task.FromResult((byte)Math.Clamp((int)Math.Round(value), 0, 100));

    }



    public Task SetDutyAsync(int fanIndex, byte dutyPercent, CancellationToken cancellationToken = default)

    {

        if (fanIndex < 0 || fanIndex >= _bindings.Count)

            return Task.CompletedTask;



        var channel = ResolveChannel(fanIndex);

        // P0-2：通道级 MinDuty/MaxDuty 优先（数据驱动）；未配置时回退全局 FanDutyLimits.Clamp。
        var clamped = ClampDuty(dutyPercent, channel);

        _bindings[fanIndex].Control.SetSoftware(clamped);

        _hardware.Update();

        return Task.CompletedTask;

    }



    /// <summary>
    /// P0-2 占空比限幅：通道级 <c>MinDuty/MaxDuty</c> 优先（BoardProfile 数据驱动），未配置时回退全局
    /// <see cref="FanDutyLimits.Clamp"/>。0% 表示停转 / zero-RPM，始终原样透传（与 FanDutyLimits 语义一致）。
    /// BoardProfile 为 null 或字段为 null 时行为与改造前完全一致。
    /// </summary>
    private static float ClampDuty(byte dutyPercent, FanChannelProfile? channel)
    {
        if (dutyPercent == 0)
            return 0f;

        if (channel is { MinDuty: not null, MaxDuty: not null })
            return (float)Math.Clamp(dutyPercent, channel.MinDuty.Value, channel.MaxDuty.Value);

        return (float)FanDutyLimits.Clamp(dutyPercent);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

}


