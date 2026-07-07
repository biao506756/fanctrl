using FanTuner.HAL.Tach;
using LibreHardwareMonitor.Hardware;

namespace FanTuner.HAL.Controllers;

public sealed class NuvotonNCTController : LhmFanControllerBase
{
    public NuvotonNCTController(IHardware hardware, string chipName, IFanTachService tachService)
        : base(hardware, chipName, "nuvoton", tachService)
    {
    }
}
