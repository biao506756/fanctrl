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

    private readonly IReadOnlyList<FanControlBinding> _bindings;

    private readonly string _hardwareIdentifier;



    protected LhmFanControllerBase(

        IHardware hardware,

        string chipName,

        string idPrefix,

        IFanTachService tachService)

    {

        _hardware = hardware;

        _tachService = tachService;

        ChipName = chipName;

        Id = $"{idPrefix}:{hardware.Identifier}";

        _hardwareIdentifier = hardware.Identifier.ToString();

        _bindings = LhmFanControlHelper.DiscoverBindings(hardware);

    }



    public string Id { get; }

    public string ChipName { get; }



    public IReadOnlyList<FanChannelInfo> DetectFans()

    {

        var profile = _tachService.ActiveProfile;



        return _bindings

            .Select(binding =>

            {

                var channel = MotherboardFanProfiles.FindByPwmIndex(profile, binding.PwmIndex);

                var name = channel?.DisplayName ?? binding.Name;

                return new FanChannelInfo(binding.PwmIndex, name, channel?.Role ?? FanRole.Other);

            })

            .ToList();

    }



    public Task<float> GetSpeedAsync(int fanIndex, CancellationToken cancellationToken = default)

    {

        if (fanIndex < 0 || fanIndex >= _bindings.Count)

            return Task.FromResult(0f);



        var profile = _tachService.ActiveProfile;

        var channel = MotherboardFanProfiles.FindByPwmIndex(profile, fanIndex);

        var tachIndex = channel?.TachIndex ?? fanIndex;



        var rpm = _tachService.GetMotherboardRpm(_hardwareIdentifier, tachIndex);

        return Task.FromResult(rpm ?? 0f);

    }



    public Task<FanTachReading> GetTachReadingAsync(int fanIndex, CancellationToken cancellationToken = default)

    {

        if (fanIndex < 0 || fanIndex >= _bindings.Count)

            return Task.FromResult(new FanTachReading(null, FanTachQuality.Unavailable));



        var profile = _tachService.ActiveProfile;

        var channel = MotherboardFanProfiles.FindByPwmIndex(profile, fanIndex);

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



        var clamped = (float)FanDutyLimits.Clamp(dutyPercent);

        _bindings[fanIndex].Control.SetSoftware(clamped);

        _hardware.Update();

        return Task.CompletedTask;

    }



    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

}


