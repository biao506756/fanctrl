using FanTuner.HAL.Tach;
using LibreHardwareMonitor.Hardware;

var c = new Computer
{
    IsCpuEnabled = true,
    IsGpuEnabled = true,
    IsMotherboardEnabled = true,
    IsControllerEnabled = true,
};
c.Open();

var tach = new FanTachService(c);
Console.WriteLine($"SuperIO reflection available: {LhmSuperIoFanTachReader.IsAvailable}");
Console.WriteLine($"Motherboard profile: {tach.ActiveProfile.ProductContains}");
Console.WriteLine();

for (var pass = 0; pass < 3; pass++)
{
    tach.Refresh();
    Console.WriteLine($"=== Pass {pass} ===");

    foreach (var snap in tach.MotherboardSnapshots)
    {
        Console.WriteLine($"[{snap.HardwareName}]");
        for (var i = 0; i < snap.Fans.Length; i++)
            Console.WriteLine($"  FANIN[{i}] = {snap.Fans[i]?.ToString() ?? "null"} RPM");
    }

    foreach (var gpu in tach.GpuFans)
        Console.WriteLine($"[GPU] {gpu.HardwareName} / {gpu.SensorName} = {gpu.Rpm?.ToString() ?? "null"} RPM");

    Console.WriteLine();
}

c.Close();
