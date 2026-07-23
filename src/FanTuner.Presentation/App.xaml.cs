using FanTuner.Application.Runtime;
using FanTuner.Infrastructure;

using FanTuner.Presentation.Services;

using FanTuner.Presentation.ViewModels;

using Microsoft.Extensions.DependencyInjection;

using Microsoft.Extensions.Hosting;

using System.IO;

using System.Windows;



namespace FanTuner.Presentation;



public partial class App : System.Windows.Application

{

    private IHost? _host;

    private TrayIconService? _trayIconService;

    private bool _launchedMinimized;



    protected override async void OnStartup(StartupEventArgs e)

    {

        base.OnStartup(e);

        _launchedMinimized = e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

        Wpf.Ui.Appearance.ApplicationThemeManager.Apply(Wpf.Ui.Appearance.ApplicationTheme.Dark);

        var environment = RuntimeEnvironmentChecker.Check();

        if (!environment.IsAdministrator)

        {

            // 仅警告，不阻断：app.manifest 已声明 requireAdministrator，
            // 正常双击即提权；风扇 PWM/电源切换会优雅降级，WMI 信息面板无需管理员。
            System.Windows.MessageBox.Show(

                "FanTuner 未以管理员身份运行，主板风扇 PWM 读写与电源计划切换可能失败。\n\n" +

                "如需完整功能，请右键程序或快捷方式，选择「以管理员身份运行」。\n" +

                "硬件信息查看等其余功能不受影响。",

                "提示：未获取管理员权限",

                MessageBoxButton.OK,

                MessageBoxImage.Information);

        }

        var appDataPath = Path.Combine(

            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),

            "FanTuner");



        _host = Host.CreateDefaultBuilder()

            .ConfigureServices(services =>

            {

                services.AddFanTunerInfrastructure(appDataPath);

                services.AddFanTunerPresentation();

            })

            .Build();



        await _host.StartAsync();



        var settings = _host.Services.GetRequiredService<AppSettingsService>();

        await settings.LoadAsync();

        await _host.Services.GetRequiredService<FanTuner.Application.ProfileManager>().InitializeAsync();



        var shell = _host.Services.GetRequiredService<ShellViewModel>();

        shell.LoadFromSettings();



        if (settings.StartWithWindows && !shell.StartWithWindows)

        {

            var startup = _host.Services.GetRequiredService<StartupRegistrationService>();

            shell.StartWithWindows = startup.IsRegistered();

        }



        var mainWindow = _host.Services.GetRequiredService<MainWindow>();

        var viewModel = _host.Services.GetRequiredService<MainViewModel>();

        mainWindow.DataContext = viewModel;

        mainWindow.SetShell(shell);



        _trayIconService = new TrayIconService(
            mainWindow,
            shell,
            _host.Services.GetRequiredService<OverlayWindowService>(),
            _host.Services.GetRequiredService<FanTuner.Application.ControlEngine>());



        await viewModel.InitializeAsync();

        _host.Services.GetRequiredService<HistoryViewModel>().Initialize();



        var firstRun = _host.Services.GetRequiredService<FirstRunService>();

        if (!await firstRun.TryShowAsync(_host.Services.GetRequiredService<FanTuner.Application.ControlEngine>()))

        {

            Shutdown();

            return;

        }



        shell.LoadFromSettings();

        mainWindow.Show();



        if (_launchedMinimized || settings.StartMinimized)

            mainWindow.Hide();



        if (settings.OverlayVisible)

            _host.Services.GetRequiredService<OverlayWindowService>().Show();

    }



    protected override async void OnExit(ExitEventArgs e)

    {

        if (_host is not null)

        {

            var shell = _host.Services.GetRequiredService<ShellViewModel>();

            await shell.PersistOnExitAsync();



            _host.Services.GetRequiredService<OverlayWindowService>().Dispose();



            var engine = _host.Services.GetRequiredService<FanTuner.Application.ControlEngine>();

            await engine.DisposeAsync();

            await _host.StopAsync();

            _host.Dispose();

        }



        _trayIconService?.Dispose();

        base.OnExit(e);

    }

}

