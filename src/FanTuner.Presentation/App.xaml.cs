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
    private Task? _shutdownTask;
    private bool _shutdownCompleted;

    public void RequestShutdown()
    {
        if (_shutdownTask is not null)
            return;

        _shutdownTask = ShutdownGracefullyAsync();
    }

    private async Task ShutdownGracefullyAsync()
    {
        var host = _host;
        if (host is null)
        {
            _shutdownCompleted = true;
            Shutdown();
            return;
        }

        var engine = host.Services.GetRequiredService<FanTuner.Application.ControlEngine>();
        try
        {
            await host.Services.GetRequiredService<MainViewModel>().FlushPendingPreferencesAsync();
            await host.Services.GetRequiredService<ShellViewModel>().PersistOnExitAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"FanTuner exit persistence failed: {ex}");
        }
        finally
        {
            try { host.Services.GetRequiredService<OverlayWindowService>().Dispose(); }
            finally
            {
                try { await engine.DisposeAsync(); }
                finally
                {
                    try { await host.StopAsync(); }
                    finally
                    {
                        try { host.Dispose(); }
                        finally
                        {
                            _host = null;
                            _shutdownCompleted = true;
                            Shutdown();
                        }
                    }
                }
            }
        }
    }



    protected override async void OnStartup(StartupEventArgs e)

    {

        base.OnStartup(e);

        _launchedMinimized = e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

        Wpf.Ui.Appearance.ApplicationThemeManager.Apply(Wpf.Ui.Appearance.ApplicationTheme.Dark);

        var environment = RuntimeEnvironmentChecker.Check();

        if (!environment.IsAdministrator)

        {

            System.Windows.MessageBox.Show(

                "FanTuner 需要管理员权限才能读写主板风扇 PWM。\n\n" +

                "请右键程序或快捷方式，选择「以管理员身份运行」。",

                "需要管理员权限",

                MessageBoxButton.OK,

                MessageBoxImage.Warning);

            Shutdown();

            return;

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



        await viewModel.PrepareAsync();

        _host.Services.GetRequiredService<HistoryViewModel>().Initialize();



        var firstRun = _host.Services.GetRequiredService<FirstRunService>();

        if (!await firstRun.TryShowAsync(_host.Services.GetRequiredService<FanTuner.Application.ControlEngine>()))

        {

            RequestShutdown();

            return;

        }



        await viewModel.StartAsync();

        shell.LoadFromSettings();

        mainWindow.Show();



        if (_launchedMinimized || settings.StartMinimized)

            mainWindow.Hide();



        if (settings.OverlayVisible)

            _host.Services.GetRequiredService<OverlayWindowService>().Show();

    }



    protected override async void OnExit(ExitEventArgs e)

    {

        // Normal user exits go through RequestShutdown and finish cleanup before
        // Shutdown() is called. This remains a fallback for external shutdowns.
        if (!_shutdownCompleted && _host is not null)

        {
            var host = _host;
            var engine = host.Services.GetRequiredService<FanTuner.Application.ControlEngine>();
            try
            {
                await host.Services.GetRequiredService<MainViewModel>().FlushPendingPreferencesAsync();
                await host.Services.GetRequiredService<ShellViewModel>().PersistOnExitAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"FanTuner exit persistence failed: {ex}");
            }
            finally
            {
                try { host.Services.GetRequiredService<OverlayWindowService>().Dispose(); }
                finally
                {
                    try { await engine.DisposeAsync(); }
                    finally
                    {
                        try { await host.StopAsync(); }
                        finally { host.Dispose(); }
                    }
                }
            }

        }



        _trayIconService?.Dispose();

        base.OnExit(e);

    }

}
