using FanTuner.Application.Diagnostics;
using FanTuner.Domain.Enums;
using FanTuner.Presentation.ViewModels;

namespace FanTuner.Presentation.Tests;

public sealed class FanDebugPanelViewModelTests
{
    [Fact]
    public void Identify_command_starts_a_short_session_for_the_selected_channel()
    {
        var service = new FanDebugSessionService();
        var viewModel = new FanDebugPanelViewModel(service);
        viewModel.SetSelectedChannel(new FanChannelViewModel
        {
            ChannelId = "nuvoton:3",
            Role = FanRole.Chassis,
            CurrentDuty = 42
        });

        viewModel.IdentifyCommand.Execute(null);

        var active = service.GetActiveOverride();
        Assert.NotNull(active);
        Assert.Equal("nuvoton", active.ControllerId);
        Assert.Equal(3, active.FanIndex);
        Assert.Equal((byte)72, active.TargetDuty);
        Assert.Contains("5 秒", viewModel.StatusText);
    }

    [Fact]
    public void Manual_debug_command_shows_the_pump_minimum_error_inline()
    {
        var service = new FanDebugSessionService();
        var viewModel = new FanDebugPanelViewModel(service);
        viewModel.SetSelectedChannel(new FanChannelViewModel
        {
            ChannelId = "nuvoton:1",
            Role = FanRole.Pump,
            CurrentDuty = 70
        });
        viewModel.ManualDuty = 55;

        viewModel.StartManualCommand.Execute(null);

        Assert.Null(service.GetActiveOverride());
        Assert.Equal("水泵手动调试不得低于 60%", viewModel.StatusText);
    }
}
