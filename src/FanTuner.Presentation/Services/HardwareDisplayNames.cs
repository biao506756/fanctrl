namespace FanTuner.Presentation.Services;

public static class HardwareDisplayNames
{
    private static readonly Dictionary<string, string> SensorNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Core (Tctl/Tdie)"] = "CPU 核心 (Tctl/Tdie)",
        ["CCD1 (Tdie)"] = "CPU CCD1 核心",
        ["CCD2 (Tdie)"] = "CPU CCD2 核心",
        ["CCDs Max (Tdie)"] = "CPU CCD 最高温",
        ["CCDs Average (Tdie)"] = "CPU CCD 平均温",
        ["SoC"] = "CPU SoC",
        ["GPU Core"] = "显卡核心",
        ["GPU Hot Spot"] = "显卡热点",
        ["GPU Memory"] = "显存",
        ["Motherboard"] = "主板",
        ["Chipset"] = "芯片组",
        ["CPU"] = "CPU",
        ["SYSTIN"] = "系统",
        ["CPUTIN"] = "CPU 插座",
        ["AUXTIN"] = "辅助",
        ["MB"] = "主板",
        ["Temperature"] = "温度",
        ["PCH"] = "南桥芯片组",
    };

    private static readonly string[] MotherboardFanHeaders =
    [
        "CPU 风扇",
        "水泵 (W_PUMP)",
        "机箱风扇 1",
        "机箱风扇 2",
        "机箱风扇 3",
        "机箱风扇 4",
        "机箱风扇 5",
        "机箱风扇 6",
        "机箱风扇 7",
    ];

    public static string FormatSensor(string hardwareName, string sensorName)
    {
        var device = TranslateHardware(hardwareName);
        var metric = TranslateSensor(sensorName);
        return $"{device} · {metric}";
    }

    public static string FormatFan(string chipName, int index, string rawName)
    {
        if (index >= 0 && index < MotherboardFanHeaders.Length
            && (chipName.Contains("Nuvoton", StringComparison.OrdinalIgnoreCase)
                || chipName.Contains("NCT", StringComparison.OrdinalIgnoreCase)
                || chipName.Contains("ITE", StringComparison.OrdinalIgnoreCase)))
        {
            return MotherboardFanHeaders[index];
        }

        var number = ExtractFanNumber(rawName);
        return number > 0 ? $"风扇 {number}" : rawName;
    }

    public static string TranslateHardware(string hardwareName)
    {
        if (hardwareName.Contains("Ryzen", StringComparison.OrdinalIgnoreCase)
            || hardwareName.Contains("Intel", StringComparison.OrdinalIgnoreCase)
            || hardwareName.Contains("AMD", StringComparison.OrdinalIgnoreCase))
            return "处理器";

        if (hardwareName.Contains("GeForce", StringComparison.OrdinalIgnoreCase)
            || hardwareName.Contains("Radeon", StringComparison.OrdinalIgnoreCase)
            || hardwareName.Contains("GPU", StringComparison.OrdinalIgnoreCase))
            return "显卡";

        if (hardwareName.Contains("Nuvoton", StringComparison.OrdinalIgnoreCase)
            || hardwareName.Contains("NCT", StringComparison.OrdinalIgnoreCase)
            || hardwareName.Contains("ITE", StringComparison.OrdinalIgnoreCase)
            || hardwareName.Contains("ASRock", StringComparison.OrdinalIgnoreCase)
            || hardwareName.Contains("Motherboard", StringComparison.OrdinalIgnoreCase))
            return "主板";

        return hardwareName;
    }

    public static string TranslateSensor(string sensorName)
    {
        if (SensorNames.TryGetValue(sensorName, out var translated))
            return translated;

        if (sensorName.StartsWith("Temperature #", StringComparison.OrdinalIgnoreCase))
        {
            var num = sensorName["Temperature #".Length..];
            return $"主板温度 {num}";
        }

        if (sensorName.StartsWith("Fan #", StringComparison.OrdinalIgnoreCase))
        {
            var num = sensorName["Fan #".Length..];
            return $"风扇 {num}";
        }

        return sensorName;
    }

    private static int ExtractFanNumber(string rawName)
    {
        var digits = new string(rawName.Where(char.IsDigit).ToArray());
        return int.TryParse(digits, out var n) ? n : 0;
    }
}
