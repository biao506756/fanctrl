using FanTuner.Domain.Enums;
using FanTuner.HAL;
using FanTuner.HAL.Controllers;
using FanTuner.HAL.Profiles;

namespace FanTuner.HAL.Tests;

/// <summary>
/// M2 acceptance: a committed <see cref="BoardProfile"/> JSON must (a) deserialize the new
/// pwmIndex/tachIndex/role fields and (b) actually drive channel identification in
/// <see cref="LhmFanControllerBase"/> — taking priority over the legacy MotherboardFanProfiles
/// mapping, while falling back to it cleanly when no profile is resolved.
/// </summary>
public sealed class BoardProfileControllerMappingTests
{
    [Fact]
    public void Msi_board_profile_parses_new_mapping_fields()
    {
        var dir = FindSourceBoardProfilesDir();
        Assert.NotNull(dir);

        var loader = new BoardProfileLoader(directory: dir);
        var profile = loader.Resolve("MSI MAG B550M MORTAR WIFI (MS-7C94)");

        Assert.NotNull(profile);
        Assert.Equal(3, profile!.Channels.Count);

        var cpu = profile.Channels[0];
        Assert.Equal("CPU_FAN", cpu.Name);
        Assert.Equal(0, cpu.PwmIndex);
        Assert.Equal(0, cpu.TachIndex);
        Assert.Equal(FanRole.Cpu, cpu.Role);

        var sys1 = profile.Channels[1];
        Assert.Equal("SYS_FAN1", sys1.Name);
        Assert.Equal(1, sys1.PwmIndex);
        Assert.Equal(1, sys1.TachIndex);
        Assert.Equal(FanRole.Chassis, sys1.Role);

        var sys2 = profile.Channels[2];
        Assert.Equal("SYS_FAN2", sys2.Name);
        Assert.Equal(2, sys2.PwmIndex);
        Assert.Equal(2, sys2.TachIndex);
        Assert.Equal(FanRole.Chassis, sys2.Role);
    }

    [Fact]
    public void Committed_msi_profile_resolves_via_default_loader()
    {
        // Mirror the production resolution path used by SuperIOAutoDetector / FanTachService.
        var profile = BoardProfileLoader.TryGet("MSI MAG B550M MORTAR WIFI (MS-7C94)");

        Assert.NotNull(profile);
        Assert.Equal(3, profile!.Channels.Count);
        Assert.Equal("CPU_FAN", profile.Channels[0].Name);
        Assert.Equal(FanRole.Cpu, profile.Channels[0].Role);
    }

    [Fact]
    public void Controller_prefers_board_profile_over_legacy_for_channel_identity()
    {
        var profile = BoardProfileLoader.TryGet("MSI MAG B550M MORTAR WIFI (MS-7C94)");
        Assert.NotNull(profile);

        // Drive the controller directly with the resolved board profile — same wiring
        // SuperIOAutoDetector performs when FanTachService.ResolvedBoardProfile is set.
        var (controller, _, _, _) = FanControllerHarness.Build(
            (hw, chip, ts) => new NuvotonNCTController(hw, chip, ts, profile),
            channels: 3);

        var fans = controller.DetectFans();

        Assert.Equal(3, fans.Count);
        Assert.Equal("CPU_FAN", fans[0].Name);
        Assert.Equal(FanRole.Cpu, fans[0].Role);
        Assert.Equal("SYS_FAN1", fans[1].Name);
        Assert.Equal(FanRole.Chassis, fans[1].Role);
        Assert.Equal("SYS_FAN2", fans[2].Name);
        Assert.Equal(FanRole.Chassis, fans[2].Role);
    }

    [Fact]
    public void Controller_falls_back_to_legacy_when_board_profile_is_null()
    {
        // No board profile -> legacy DefaultNuvoton mapping (PwmIndex 0 = "CPU 风扇", role Cpu).
        var (controller, _, _, _) = FanControllerHarness.Build(
            (hw, chip, ts) => new NuvotonNCTController(hw, chip, ts),
            channels: 3);

        var fans = controller.DetectFans();

        Assert.Equal(3, fans.Count);
        Assert.Equal("CPU 风扇", fans[0].Name);
        Assert.Equal(FanRole.Cpu, fans[0].Role);
    }

    private static string? FindSourceBoardProfilesDir()
    {
        var dir = AppContext.BaseDirectory;
        for (var i = 0; i < 8; i++)
        {
            var candidate = Path.Combine(dir, "src", "FanTuner.HAL", "Profiles", "BoardProfiles");
            if (Directory.Exists(candidate))
                return candidate;

            var parent = Path.GetDirectoryName(dir);
            if (parent is null)
                break;

            dir = parent;
        }

        return null;
    }
}
