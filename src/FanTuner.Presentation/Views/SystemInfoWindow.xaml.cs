using FanTuner.Presentation.ViewModels;

namespace FanTuner.Presentation.Views;

public partial class SystemInfoWindow
{
    public SystemInfoWindow(SystemInfoViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += (_, _) => viewModel.LoadInitial();
    }
}
