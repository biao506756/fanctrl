using FanTuner.HAL.Abstractions;
using FanTuner.HAL.Controllers;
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

        // P0-5：容错增强。Nuvoton/NCT 优先（双品牌固件名同时含 NCT 与 ITE 字样时按 NCT 识别，
        // 因为 NCT 才是真正的 SuperIO 控制芯片）；补充常见别名：Winbond / W83 归属 Nuvoton 兼容族，
        // IT8 覆盖 "IT8686E" 等仅以 IT 前缀命名的固件，避免漏判。
        if (ContainsAny(hardware.Name, "Nuvoton", "NCT", "Winbond", "W83"))
        {
            return new NuvotonNCTController(hardware, hardware.Name, tachService, tachService.ResolvedBoardProfile);
        }

        if (ContainsAny(hardware.Name, "ITE", "IT8"))
        {
            return new IT87xxController(hardware, hardware.Name, tachService, tachService.ResolvedBoardProfile);
        }

        return null;
    }

    /// <summary>
    /// P0-5：大小写不敏感的子串包含匹配，任一 token 命中即返回 <c>true</c>。
    /// 用于 SuperIO 芯片名嗅探，便于扩展别名而保持调用点整洁。
    /// </summary>
    private static bool ContainsAny(string text, params string[] tokens)
    {
        foreach (var token in tokens)
            if (text.Contains(token, StringComparison.OrdinalIgnoreCase))
                return true;

        return false;
    }

    private static bool HasFanControls(IHardware hardware)
    {
        if (hardware.Sensors.Any(s => s.Control is not null))
            return true;

        return hardware.SubHardware.Any(HasFanControls);
    }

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
