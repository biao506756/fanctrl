using FanTuner.HAL.Abstractions;
using FanTuner.HAL.Controllers;
using FanTuner.HAL.Profiles;
using FanTuner.HAL.Tach;
using LibreHardwareMonitor.Hardware;

namespace FanTuner.HAL;

public static class SuperIOAutoDetector
{
    private static readonly Dictionary<ushort, string> KnownChipIds = new()
    {
        [0xD42] = "NCT6775F",
        [0xD352] = "NCT6776F",
        [0xD428] = "NCT6779D",
        [0xD121] = "NCT6791D",
        [0xD122] = "NCT6792D",
        [0xD123] = "NCT6793D",
        [0xD124] = "NCT6795D",
        [0xD126] = "NCT6796D",
        [0xD127] = "NCT6797D",
        [0xD128] = "NCT6798D",
        [0xD129] = "NCT6799D",
        [0x8686] = "IT8686E",
        [0x8688] = "IT8688E",
        [0x8705] = "IT8705F",
    };

    public static IFanController? TryCreateController(IHardware hardware, IFanTachService tachService)
    {
        if (!HasFanControls(hardware))
            return null;

        if (hardware.Name.Contains("Nuvoton", StringComparison.OrdinalIgnoreCase)
            || hardware.Name.Contains("NCT", StringComparison.OrdinalIgnoreCase))
        {
            return new NuvotonNCTController(hardware, hardware.Name, tachService, tachService.ResolvedBoardProfile);
        }

        if (hardware.Name.Contains("ITE", StringComparison.OrdinalIgnoreCase))
        {
            return new IT87xxController(hardware, hardware.Name, tachService, tachService.ResolvedBoardProfile);
        }

        return null;
    }

    private static bool HasFanControls(IHardware hardware)
    {
        if (hardware.Sensors.Any(s => s.Control is not null))
            return true;

        return hardware.SubHardware.Any(HasFanControls);
    }

    /// <summary>
    /// Resolves a data-driven board profile for the detected motherboard model.
    /// Prefer this over LHM auto-detection when a verified JSON profile exists;
    /// returns <c>null</c> to fall back to the existing LHM auto-detection path.
    /// </summary>
    /// <remarks>
    /// 当前为数据驱动映射源，尚未被控制器消费，仅作能力验证。控制器仍走 legacy
    /// <c>MotherboardFanProfiles</c> + LHM 自动探测；接入控制器排期见 T6。
    /// </remarks>
    public static BoardProfile? TryResolveBoardProfile(string? boardModel)
        => BoardProfileLoader.TryGet(boardModel);

    public static bool TryMatchChipId(ushort chipId, out string chipName)
    {
        if (KnownChipIds.TryGetValue(chipId, out var name))
        {
            chipName = name;
            return true;
        }

        chipName = $"Unknown (0x{chipId:X4})";
        return false;
    }
}
