using FanTuner.Application;
using FanTuner.Application.Runtime;
using FanTuner.Presentation.Services;
using FanTuner.Presentation.ViewModels;
using FanTuner.Presentation.Views;
using System.Reflection;
using System.Windows;

namespace FanTuner.Presentation.Services;

public sealed class FirstRunService
{
    private readonly AppSettingsService _settings;
    private readonly FirstRunWelcomeWindow _welcomeWindow;
    private readonly ShellViewModel _shell;

    public FirstRunService(
        AppSettingsService settings,
        FirstRunWelcomeWindow welcomeWindow,
        ShellViewModel shell)
    {
        _settings = settings;
        _welcomeWindow = welcomeWindow;
        _shell = shell;
    }

    public bool ShouldShow() => !_settings.HasCompletedFirstRun;

    public async Task<bool> TryShowAsync(ControlEngine engine, CancellationToken cancellationToken = default)
    {
        if (!ShouldShow())
            return true;

        var environment = RuntimeEnvironmentChecker.Check();
        var version = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.2.0";

        _welcomeWindow.Initialize(environment, engine, version);
        var accepted = _welcomeWindow.ShowDialog() == true;
        if (!accepted)
            return false;

        _shell.LoadFromSettings();
        await _settings.SaveAsync(cancellationToken);
        return true;
    }
}
