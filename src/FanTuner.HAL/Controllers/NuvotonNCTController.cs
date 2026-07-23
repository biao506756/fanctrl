using FanTuner.HAL.Profiles;
using FanTuner.HAL.Tach;
using LibreHardwareMonitor.Hardware;

namespace FanTuner.HAL.Controllers;

public sealed class NuvotonNCTController : LhmFanControllerBase
{
    public NuvotonNCTController(
        IHardware hardware,
        string chipName,
        IFanTachService tachService,
        BoardProfile? boardProfile = null)
        : base(hardware, chipName, "nuvoton", tachService, boardProfile)
    {
    }
}
