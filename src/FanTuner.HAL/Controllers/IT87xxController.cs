using FanTuner.HAL.Tach;
using LibreHardwareMonitor.Hardware;

namespace FanTuner.HAL.Controllers;

public sealed class IT87xxController : LhmFanControllerBase
{
    public IT87xxController(IHardware hardware, string chipName, IFanTachService tachService)
        : base(hardware, chipName, "ite", tachService)
    {
    }
}
