using FanTuner.Application;
using FanTuner.Application.Runtime;
using FanTuner.Presentation.ViewModels;
using System.Drawing;
using System.Windows;
using System.Windows.Forms;

namespace FanTuner.Presentation.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly Window _mainWindow;
    private readonly ShellViewModel _shell;
    private readonly OverlayWindowService _overlay;
    private readonly ControlEngine _controlEngine;
    private TrayIconKind _currentKind = TrayIconKind.Normal;

    public TrayIconService(
        Window mainWindow,
        ShellViewModel shell,
        OverlayWindowService overlay,
        ControlEngine controlEngine)
    {
        _mainWindow = mainWindow;
        _shell = shell;
        _overlay = overlay;
        _controlEngine = controlEngine;
        _notifyIcon = new NotifyIcon
        {
            Text = "FanTuner 风扇控制",
            Icon = AppIconProvider.GetTrayIcon(),
            Visible = true
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add("显示主界面", null, (_, _) => ShowMainWindow());
        menu.Items.Add("显示/隐藏浮窗", null, (_, _) => ToggleOverlay());
        menu.Items.Add("-");
        menu.Items.Add("关于 FanTuner", null, (_, _) => _shell.ShowAboutCommand.Execute(null));
        menu.Items.Add("退出", null, (_, _) =>
        {
            if (System.Windows.Application.Current is App app)
                app.RequestShutdown();
            else
                System.Windows.Application.Current.Shutdown();
        });
        _notifyIcon.ContextMenuStrip = menu;
        _notifyIcon.DoubleClick += (_, _) => ShowMainWindow();

        _mainWindow.StateChanged += OnMainWindowStateChanged;
        _mainWindow.Closing += OnMainWindowClosing;
        _controlEngine.StateUpdated += OnControlStateUpdated;
    }

    private void OnControlStateUpdated(object? sender, ControlEngineState state)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() => ApplyTrayState(state));
    }

    private void ApplyTrayState(ControlEngineState state)
    {
        var kind = TrayIconStateMapper.Resolve(state);
        if (kind != _currentKind)
        {
            _currentKind = kind;
            _notifyIcon.Icon = AppIconProvider.GetTrayIcon(kind);
        }

        _notifyIcon.Text = TrimTooltip(TrayIconStateMapper.BuildTooltip(state));
    }

    private static string TrimTooltip(string text)
        => text.Length <= 63 ? text : text[..60] + "…";

    private void ToggleOverlay()
    {
        _overlay.Toggle();
        _shell.SyncOverlayVisible(_overlay.IsVisible);
    }

    private void OnMainWindowStateChanged(object? sender, EventArgs e)
    {
        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.Hide();
            _notifyIcon.ShowBalloonTip(2500, "FanTuner", "已在后台运行，点击托盘图标可恢复窗口。", ToolTipIcon.Info);
        }
    }

    private void OnMainWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        e.Cancel = true;
        _mainWindow.Hide();
    }

    private void ShowMainWindow()
    {
        _mainWindow.Show();
        _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    public void Dispose()
    {
        _controlEngine.StateUpdated -= OnControlStateUpdated;
        _mainWindow.StateChanged -= OnMainWindowStateChanged;
        _mainWindow.Closing -= OnMainWindowClosing;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
