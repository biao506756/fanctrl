using System.Management;
using System.Runtime.InteropServices;
using FanTuner.HAL;

namespace FanTuner.HAL.SystemInfo;

/// <summary>
/// Collects CPU-Z level hardware information via WMI, optionally enriched from the shared
/// <see cref="IHardwareSession"/> (same LHM <c>Computer</c> as telemetry/control — never opens a second session).
/// </summary>
public sealed class SystemInfoService
{
    private readonly IHardwareSession _hardwareSession;

    public SystemInfoService(IHardwareSession hardwareSession)
    {
        _hardwareSession = hardwareSession;
    }

    public SystemInfoSnapshot Collect()
    {
        var motherboard = CollectMotherboard();
        motherboard = EnrichMotherboardFromSession(motherboard);

        return new SystemInfoSnapshot
        {
            Cpu = CollectCpu(),
            Motherboard = motherboard,
            Memory = CollectMemory(),
            Gpus = CollectGpus(),
            OsName = RuntimeInformation.OSDescription,
            MachineName = Environment.MachineName,
            Timestamp = DateTime.Now
        };
    }

    private MotherboardInfo EnrichMotherboardFromSession(MotherboardInfo board)
    {
        if (!_hardwareSession.IsInitialized)
            return board;

        var sessionName = _hardwareSession.FanTachService.MotherboardName;
        if (string.IsNullOrWhiteSpace(sessionName))
            return board;

        // Prefer WMI product when present; otherwise fill gap from the shared LHM session.
        if (!string.IsNullOrWhiteSpace(board.Product))
            return board;

        return new MotherboardInfo
        {
            Manufacturer = board.Manufacturer,
            Product = sessionName,
            Version = board.Version,
            SerialNumber = board.SerialNumber,
            BiosVendor = board.BiosVendor,
            BiosVersion = board.BiosVersion,
            BiosDate = board.BiosDate,
            IsUefi = board.IsUefi
        };
    }

    private static CpuInfo CollectCpu()
    {
        using var searcher = new ManagementObjectSearcher(
            "SELECT Name, Manufacturer, MaxClockSpeed, CurrentClockSpeed, NumberOfCores, " +
            "NumberOfLogicalProcessors, SocketDesignation, Architecture, Family, Level, " +
            "ProcessorId, Description, Caption FROM Win32_Processor");

        foreach (ManagementObject obj in searcher.Get())
        {
            var cpu = new CpuInfo
            {
                Name = SafeString(obj["Name"]),
                Manufacturer = SafeString(obj["Manufacturer"]),
                MaxClockSpeedMHz = SafeInt(obj["MaxClockSpeed"]),
                CurrentClockSpeedMHz = SafeInt(obj["CurrentClockSpeed"]),
                NumberOfCores = SafeInt(obj["NumberOfCores"]),
                NumberOfLogicalProcessors = SafeInt(obj["NumberOfLogicalProcessors"]),
                SocketDesignation = SafeString(obj["SocketDesignation"]),
                Architecture = SafeUShort(obj["Architecture"]),
                Family = SafeUShort(obj["Family"]),
                Level = SafeUShort(obj["Level"]),
                ProcessorId = SafeString(obj["ProcessorId"]),
                Description = SafeString(obj["Description"]),
                Caption = SafeString(obj["Caption"])
            };
            return FillCacheSizes(cpu);
        }

        return new CpuInfo { Name = "Unable to query" };
    }

    private static CpuInfo FillCacheSizes(CpuInfo cpu)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, Level, MaxCacheSize, CacheType FROM Win32_CacheMemory " +
                "WHERE Level IN (1, 2, 3)");

            foreach (ManagementObject obj in searcher.Get())
            {
                var level = SafeInt(obj["Level"]);
                var size = SafeInt(obj["MaxCacheSize"]);  // KB
                var cacheType = SafeString(obj["CacheType"]);

                switch (level)
                {
                    case 3:
                        cpu = cpu with { L3CacheKB = size > 0 ? size : cpu.L3CacheKB };
                        break;
                    case 2:
                        cpu = cpu with { L2CacheKB = size > 0 ? size : cpu.L2CacheKB };
                        break;
                    case 1:
                        if (cacheType.Contains("Data", StringComparison.OrdinalIgnoreCase))
                            cpu = cpu with { L1DataCacheKB = size > 0 ? size : cpu.L1DataCacheKB };
                        else if (cacheType.Contains("Instruction", StringComparison.OrdinalIgnoreCase))
                            cpu = cpu with { L1InstructionCacheKB = size > 0 ? size : cpu.L1InstructionCacheKB };
                        else
                        {
                            cpu = cpu with
                            {
                                L1DataCacheKB = size > 0 ? size : cpu.L1DataCacheKB,
                                L1InstructionCacheKB = size > 0 ? size : cpu.L1InstructionCacheKB
                            };
                        }
                        break;
                }
            }
        }
        catch
        {
            // Cache query is best-effort; CPU core fields remain valid.
        }

        return cpu;
    }

    private static MotherboardInfo CollectMotherboard()
    {
        var board = new MotherboardInfo();

        // Win32_BaseBoard
        using (var searcher = new ManagementObjectSearcher(
                   "SELECT Manufacturer, Product, Version, SerialNumber FROM Win32_BaseBoard"))
        {
            foreach (ManagementObject obj in searcher.Get())
            {
                board = board with
                {
                    Manufacturer = SafeString(obj["Manufacturer"]),
                    Product = SafeString(obj["Product"]),
                    Version = SafeString(obj["Version"]),
                    SerialNumber = SafeString(obj["SerialNumber"])
                };
                break;
            }
        }

        // Win32_BIOS
        using (var searcher = new ManagementObjectSearcher(
                   "SELECT Manufacturer, SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS"))
        {
            foreach (ManagementObject obj in searcher.Get())
            {
                var rawDate = SafeString(obj["ReleaseDate"]);
                board = board with
                {
                    BiosVendor = SafeString(obj["Manufacturer"]),
                    BiosVersion = SafeString(obj["SMBIOSBIOSVersion"]),
                    BiosDate = rawDate.Length >= 8 ? rawDate[..8] : rawDate,
                    IsUefi = DetectUefi()
                };
                break;
            }
        }

        return board;
    }

    private static bool DetectUefi()
    {
        // Check for UEFI by looking for the EFI partition directory
        return Directory.Exists(@"C:\Windows\Boot\EFI") &&
               Directory.Exists(Environment.GetFolderPath(Environment.SpecialFolder.Windows) + @"\Boot\EFI");
    }

    private static MemoryInfo CollectMemory()
    {
        var modules = new List<MemoryModule>();

        using (var searcher = new ManagementObjectSearcher(
                   "SELECT Manufacturer, PartNumber, SerialNumber, DeviceLocator, Capacity, " +
                   "Speed, ConfiguredClockSpeed, MemoryType, FormFactor FROM Win32_PhysicalMemory"))
        {
            foreach (ManagementObject obj in searcher.Get())
            {
                modules.Add(new MemoryModule
                {
                    Manufacturer = SafeString(obj["Manufacturer"]),
                    PartNumber = SafeString(obj["PartNumber"]),
                    SerialNumber = SafeString(obj["SerialNumber"]),
                    DeviceLocator = SafeString(obj["DeviceLocator"]),
                    CapacityBytes = SafeLong(obj["Capacity"]),
                    SpeedMHz = SafeInt(obj["Speed"]),
                    ConfiguredSpeedMHz = SafeInt(obj["ConfiguredClockSpeed"]),
                    MemoryType = SafeUShort(obj["MemoryType"]),
                    FormFactor = SafeUShort(obj["FormFactor"])
                });
            }
        }

        // Prefer summing DIMM capacities; fall back to Win32_ComputerSystem physical memory.
        var totalMemory = modules.Sum(m => m.CapacityBytes);
        if (totalMemory <= 0)
            totalMemory = QueryTotalPhysicalMemoryBytes();

        return new MemoryInfo
        {
            Modules = modules,
            TotalPhysicalBytes = totalMemory
        };
    }

    private static long QueryTotalPhysicalMemoryBytes()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT TotalPhysicalMemory FROM Win32_ComputerSystem");
            foreach (ManagementObject obj in searcher.Get())
            {
                var bytes = SafeLong(obj["TotalPhysicalMemory"]);
                if (bytes > 0)
                    return bytes;
            }
        }
        catch
        {
            // WMI may be unavailable; leave total as 0.
        }

        return 0;
    }

    private static List<GpuInfo> CollectGpus()
    {
        var gpus = new List<GpuInfo>();

        using var searcher = new ManagementObjectSearcher(
            "SELECT Name, AdapterCompatibility, DriverVersion, DriverDate, " +
            "AdapterRAM, CurrentRefreshRate, CurrentHorizontalResolution, " +
            "CurrentVerticalResolution, CurrentBitsPerPixel, VideoProcessor, " +
            "VideoArchitecture, VideoModeDescription, PNPDeviceID FROM Win32_VideoController " +
            "WHERE PNPDeviceID IS NOT NULL");

        foreach (ManagementObject obj in searcher.Get())
        {
            gpus.Add(new GpuInfo
            {
                Name = SafeString(obj["Name"]),
                AdapterCompatibility = SafeString(obj["AdapterCompatibility"]),
                DriverVersion = SafeString(obj["DriverVersion"]),
                DriverDate = SafeString(obj["DriverDate"])?.Length >= 8
                    ? SafeString(obj["DriverDate"])[..8]
                    : SafeString(obj["DriverDate"]),
                AdapterRamBytes = SafeLong(obj["AdapterRAM"]),
                CurrentRefreshRateHz = SafeInt(obj["CurrentRefreshRate"]),
                CurrentHorizontalRes = SafeUInt(obj["CurrentHorizontalResolution"]),
                CurrentVerticalRes = SafeUInt(obj["CurrentVerticalResolution"]),
                CurrentBitsPerPixel = SafeUShort(obj["CurrentBitsPerPixel"]),
                VideoProcessor = SafeString(obj["VideoProcessor"]),
                VideoArchitecture = SafeString(obj["VideoArchitecture"]),
                VideoModeDescription = SafeString(obj["VideoModeDescription"]),
                PnpDeviceId = SafeString(obj["PNPDeviceID"])
            });
        }

        return gpus;
    }

    // ---- Safe accessors ----

    private static string SafeString(object? value) => value?.ToString()?.Trim() ?? string.Empty;
    private static int SafeInt(object? value) => value is not null && int.TryParse(value.ToString(), out var r) ? r : 0;
    private static long SafeLong(object? value) => value is not null && long.TryParse(value.ToString(), out var r) ? r : 0;
    private static uint SafeUInt(object? value) => value is not null && uint.TryParse(value.ToString(), out var r) ? r : 0;
    private static ushort SafeUShort(object? value) => value is not null && ushort.TryParse(value.ToString(), out var r) ? r : (ushort)0;
}
