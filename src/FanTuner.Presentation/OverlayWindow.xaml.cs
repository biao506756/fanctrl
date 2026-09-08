using FanTuner.Presentation.Services;
using FanTuner.Presentation.ViewModels;
using System.Windows;
using System.Windows.Input;

namespace FanTuner.Presentation;

public partial class OverlayWindow : Window
{
    private readonly AppSettingsService _settings;
    private readonly OverlayWindowService _overlayService;
    private readonly ShellViewModel _shell;

    public OverlayWindow(
        OverlayViewModel viewModel,
        AppSettingsService settings,
        OverlayWindowService overlayService,
        ShellViewModel shell)
    {
        _settings = settings;
        _overlayService = overlayService;
        _shell = shell;
        InitializeComponent();
        DataContext = viewModel;
        ApplyMode(settings.OverlayMode);
        Opacity = settings.OverlayOpacity;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        // 背景亚克力模糊（苹果式毛玻璃）。失败时保持半透明背景，仍可正常阅读。
        Interop.WindowEffects.TryEnableAcrylicBlur(this, 0xB41B1D22);
    }

    public void ApplyMode(Models.OverlayMode mode)
    {
        var isCompact = mode == Models.OverlayMode.Compact;
        CompactPanel.Visibility = isCompact ? Visibility.Visible : Visibility.Collapsed;
        PanelPanel.Visibility = isCompact ? Visibility.Collapsed : Visibility.Visible;
        MinWidth = isCompact ? 480 : 360;
        MaxWidth = isCompact ? 900 : 420;
    }

    public void RefreshLayout() { }

    private void OnDragStart(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void OnCompactMode(object sender, RoutedEventArgs e)
    {
        _shell.OverlayMode = Models.OverlayMode.Compact;
    }

    private void OnPanelMode(object sender, RoutedEventArgs e)
    {
        _shell.OverlayMode = Models.OverlayMode.Panel;
    }

    private void OnOpacity70(object sender, RoutedEventArgs e) => SetOpacity(0.7);
    private void OnOpacity85(object sender, RoutedEventArgs e) => SetOpacity(0.85);
    private void OnOpacity100(object sender, RoutedEventArgs e) => SetOpacity(1.0);

    private void SetOpacity(double value)
    {
        Opacity = value;
        _settings.OverlayOpacity = value;
        _overlayService.SetOpacity(value);
    }

    private void OnCloseOverlay(object sender, RoutedEventArgs e)
    {
        _overlayService.Hide();
        _shell.SyncOverlayVisible(false);
    }
}
