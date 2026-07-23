using FanTuner.HAL.Abstractions;
using FanTuner.HAL.Profiles;
using FanTuner.HAL.Tach;
using LibreHardwareMonitor.Hardware;

namespace FanTuner.HAL.Tests;

/// <summary>
/// 纯内存、无真实硬件的 LHM 替身，用于在没有管理员权限 / 真实 EC 驱动的 CI 环境里
/// 实例化并驱动 <see cref="LhmFanControllerBase"/> 的派生控制器。
/// 这里直接实现 LHM 既有的 <see cref="IHardware"/> / <see cref="ISensor"/> / <see cref="IControl"/> 接口，
/// 因此不需要为生产代码引入任何新的 seam 或抽象。
/// </summary>

/// <summary>可记录写入调用的 IControl 替身。</summary>
public sealed class FakeControl : IControl
{
    private float _softwareValue;

    public FakeControl(ISensor sensor) => Sensor = sensor;

    /// <summary>最后一次通过 SetSoftware 写入的值（即底层 PWM 写入的替身）。</summary>
    public float LastSoftwareSet { get; private set; }

    /// <summary>SetSoftware 被调用次数，用于断言是否真正写入底层。</summary>
    public int SetSoftwareCallCount { get; private set; }

    public ControlMode ControlMode => ControlMode.Software;
    public Identifier Identifier { get; } = new Identifier("fake", "ctrl");
    public ISensor Sensor { get; }

    public float SoftwareValue
    {
        get => _softwareValue;
        set => _softwareValue = value;
    }

    public float MinSoftwareValue => 0f;
    public float MaxSoftwareValue => 100f;

    public void SetSoftware(float value)
    {
        _softwareValue = value;
        LastSoftwareSet = value;
        SetSoftwareCallCount++;
    }

    public void SetDefault() { }

    public void Accept(IVisitor visitor) { }

    public void Traverse(IVisitor visitor) { }
}

/// <summary>ISensor 替身，构造时自动挂一个 FakeControl。</summary>
public sealed class FakeSensor : ISensor
{
    public FakeSensor(string name, SensorType sensorType = SensorType.Control, float? value = null)
    {
        Name = name;
        SensorType = sensorType;
        Value = value;
        Control = new FakeControl(this);
    }

    public string Name { get; set; }
    public Identifier Identifier { get; } = new Identifier("fake", "sensor");
    public SensorType SensorType { get; }
    public HardwareType HardwareType => HardwareType.Motherboard;
    public IHardware? Hardware { get; set; }
    public IHardware? Parent { get; set; }
    public int Index => 0;
    public bool IsDefaultHidden => false;
    public float? Value { get; }
    public float? Min => null;
    public float? Max => null;
    public IReadOnlyList<IParameter> Parameters => Array.Empty<IParameter>();
    public IEnumerable<SensorValue> Values => Array.Empty<SensorValue>();
    public TimeSpan ValuesTimeWindow { get; set; }
    public IControl Control { get; }

    public void ResetMin() { }
    public void ResetMax() { }
    public void ClearValues() { }
    public void Accept(IVisitor visitor) { }
    public void Traverse(IVisitor visitor) { }
}

/// <summary>IHardware 替身，可记录 Update() 调用次数。</summary>
public sealed class FakeHardware : IHardware
{
    public FakeHardware(params FakeSensor[] sensors)
    {
        Sensors = sensors;
        foreach (var s in sensors)
        {
            s.Hardware = this;
            s.Parent = this;
        }
    }

    public string Name { get; set; } = "FakeHardware";
    public Identifier Identifier { get; } = new Identifier("fake", "0");
    public HardwareType HardwareType => HardwareType.Motherboard;
    public IHardware? Parent => null;
    public ISensor[] Sensors { get; }
    public IHardware[] SubHardware => Array.Empty<IHardware>();
    public IDictionary<string, string> Properties => new Dictionary<string, string>();

    /// <summary>Update() 调用次数，控制器在 GetDuty / SetDuty 时都会触发。</summary>
    public int UpdateCallCount { get; private set; }

    public event SensorEventHandler? SensorAdded;
    public event SensorEventHandler? SensorRemoved;

    public void Update() => UpdateCallCount++;
    public string GetReport() => string.Empty;
    public void Accept(IVisitor visitor) { }
    public void Traverse(IVisitor visitor) { }
    public void Close() { }
}

/// <summary>IFanTachService 替身，rpm 由调用方按 tachIndex 提供，不触碰真实硬件。</summary>
public sealed class StubTachService : IFanTachService
{
    private readonly Func<int, float?> _rpmByTachIndex;

    public StubTachService(Func<int, float?>? rpmByTachIndex = null)
    {
        _rpmByTachIndex = rpmByTachIndex ?? (_ => null);
        // 与生产行为一致：主板名未知时回退到 DefaultNuvoton 档案。
        ActiveProfile = MotherboardFanProfiles.Resolve(null);
    }

    /// <summary>记录最近一次 GetMotherboardRpm 请求的 tachIndex，用于断言控制器正确完成了 fanIndex→tachIndex 映射。</summary>
    public int? LastTachIndexRequested { get; private set; }

    public MotherboardFanProfile ActiveProfile { get; }
    public string? MotherboardName => null;
    public IReadOnlyList<GpuFanTachSnapshot> GpuFans => Array.Empty<GpuFanTachSnapshot>();
    public IReadOnlyList<SuperIoFanTachSnapshot> MotherboardSnapshots => Array.Empty<SuperIoFanTachSnapshot>();
    public BoardProfile? ResolvedBoardProfile { get; set; }

    public void Refresh() { }

    public float? GetMotherboardRpm(string hardwareIdentifier, int tachIndex)
    {
        LastTachIndexRequested = tachIndex;
        return _rpmByTachIndex(tachIndex);
    }
}

/// <summary>构造控制器 + 其依赖替身的便捷工厂，供 Nuvoton / IT87xx 两组测试共用。</summary>
public static class FanControllerHarness
{
    public static (IFanController Controller, FakeHardware Hardware, IReadOnlyList<FakeControl> Controls, StubTachService Tach)
        Build(Func<IHardware, string, IFanTachService, IFanController> factory, int channels, Func<int, float?>? rpmByTach = null)
    {
        var sensors = new List<FakeSensor>();
        var controls = new List<FakeControl>();
        for (var i = 0; i < channels; i++)
        {
            var sensor = new FakeSensor($"Fan #{i + 1}");
            sensors.Add(sensor);
            controls.Add((FakeControl)sensor.Control);
        }

        var hardware = new FakeHardware(sensors.ToArray());
        var tach = new StubTachService(rpmByTach);
        var controller = factory(hardware, "TestChip", tach);
        return (controller, hardware, controls, tach);
    }
}
