using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FanTuner.HAL.SystemInfo;
using System.Collections.ObjectModel;

namespace FanTuner.Presentation.ViewModels;

public sealed partial class SystemInfoViewModel : ObservableObject
{
    private readonly SystemInfoService _systemInfo;

    public SystemInfoViewModel(SystemInfoService systemInfo)
    {
        _systemInfo = systemInfo;
    }

    [ObservableProperty]
    private string _cpuName = "—";

    [ObservableProperty]
    private string _cpuCodename = "—";

    [ObservableProperty]
    private string _cpuTechnology = "—";

    [ObservableProperty]
    private string _cpuCoresThreads = "—";

    [ObservableProperty]
    private string _cpuSocket = "—";

    [ObservableProperty]
    private string _cpuFamily = "—";

    [ObservableProperty]
    private string _cpuClock = "—";

    [ObservableProperty]
    private string _cpuArchitecture = "—";

    [ObservableProperty]
    private string _cpuProcessorId = "—";

    [ObservableProperty]
    private string _l1Cache = "—";

    [ObservableProperty]
    private string _l2Cache = "—";

    [ObservableProperty]
    private string _l3Cache = "—";

    [ObservableProperty]
    private string _mbBoard = "—";

    [ObservableProperty]
    private string _mbSerial = "—";

    [ObservableProperty]
    private string _mbBios = "—";

    [ObservableProperty]
    private string _memTotal = "—";

    [ObservableProperty]
    private string _memType = "—";

    [ObservableProperty]
    private string _memChannel = "—";

    [ObservableProperty]
    private string _osName = "—";

    [ObservableProperty]
    private string _machineName = "—";

    [ObservableProperty]
    private string _collectedAt = "—";

    public ObservableCollection<MemoryModuleViewModel> MemoryModules { get; } = [];
    public ObservableCollection<GpuInfoViewModel> Gpus { get; } = [];

    [RelayCommand]
    private void Refresh()
    {
        var snapshot = _systemInfo.Collect();
        ApplySnapshot(snapshot);
    }

    public void LoadInitial()
    {
        var snapshot = _systemInfo.Collect();
        ApplySnapshot(snapshot);
    }

    private void ApplySnapshot(SystemInfoSnapshot s)
    {
        // CPU
        CpuName = string.IsNullOrWhiteSpace(s.Cpu.Name) ? "Unable to query" : s.Cpu.Name;
        CpuCodename = s.Cpu.Codename;
        CpuTechnology = s.Cpu.Technology;
        CpuCoresThreads = s.Cpu.CoreDisplay;
        CpuSocket = s.Cpu.SocketDesignation;
        CpuFamily = $"Family {s.Cpu.Family}, Model {s.Cpu.Level}";
        CpuClock = s.Cpu.ClockDisplay;
        CpuArchitecture = s.Cpu.ArchitectureDisplay;
        CpuProcessorId = s.Cpu.ProcessorId;

        // Cache
        L1Cache = s.Cpu.L1CacheDisplay;
        L2Cache = s.Cpu.L2CacheDisplay;
        L3Cache = s.Cpu.L3CacheDisplay;

        // Motherboard
        MbBoard = s.Motherboard.BoardDisplay;
        MbSerial = string.IsNullOrWhiteSpace(s.Motherboard.SerialNumber)
            ? "—" : s.Motherboard.SerialNumber;
        MbBios = s.Motherboard.BiosDisplay;

        // Memory
        MemTotal = s.Memory.TotalDisplay;
        MemType = s.Memory.MemoryTypeDisplay;
        MemChannel = s.Memory.ChannelDisplay;

        MemoryModules.Clear();
        foreach (var m in s.Memory.Modules)
        {
            MemoryModules.Add(new MemoryModuleViewModel
            {
                Slot = m.DeviceLocator,
                Capacity = m.CapacityDisplay,
                Type = m.DdrTypeDisplay,
                Speed = m.SpeedDisplay,
                Manufacturer = m.Manufacturer,
                PartNumber = m.PartNumber,
                FormFactor = m.FormFactorDisplay
            });
        }

        // GPU
        Gpus.Clear();
        foreach (var g in s.Gpus)
        {
            Gpus.Add(new GpuInfoViewModel
            {
                Name = g.Name,
                Vram = g.VramDisplay,
                Driver = g.DriverDisplay,
                Resolution = g.ResolutionDisplay,
                Vendor = g.AdapterCompatibility,
                VideoProcessor = g.VideoProcessor
            });
        }

        // System
        OsName = s.OsName;
        MachineName = s.MachineName;
        CollectedAt = s.Timestamp.ToString("yyyy-MM-dd HH:mm:ss");
    }
}

public sealed class MemoryModuleViewModel
{
    public string Slot { get; init; } = "—";
    public string Capacity { get; init; } = "—";
    public string Type { get; init; } = "—";
    public string Speed { get; init; } = "—";
    public string Manufacturer { get; init; } = "—";
    public string PartNumber { get; init; } = "—";
    public string FormFactor { get; init; } = "—";
}

public sealed class GpuInfoViewModel
{
    public string Name { get; init; } = "—";
    public string Vram { get; init; } = "—";
    public string Driver { get; init; } = "—";
    public string Resolution { get; init; } = "—";
    public string Vendor { get; init; } = "—";
    public string VideoProcessor { get; init; } = "—";
}
