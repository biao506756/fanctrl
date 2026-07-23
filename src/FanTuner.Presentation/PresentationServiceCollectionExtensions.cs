using FanTuner.Application.Diagnostics;
using FanTuner.Presentation.Services;
using FanTuner.Presentation.ViewModels;
using FanTuner.Presentation.Views;
using Microsoft.Extensions.DependencyInjection;

namespace FanTuner.Presentation;

public static class PresentationServiceCollectionExtensions
{
    public static IServiceCollection AddFanTunerPresentation(this IServiceCollection services)
    {
        services.AddSingleton<AppSettingsService>();
        services.AddSingleton<StartupRegistrationService>();
        services.AddSingleton<FirstRunViewModel>();
        services.AddSingleton<FirstRunWelcomeWindow>();
        services.AddSingleton<FirstRunService>();
        services.AddSingleton<HardwareDiagnosticsBuilder>();
        services.AddSingleton<OverlayViewModel>();
        services.AddSingleton<OverlayWindowService>();
        services.AddSingleton<HistoryViewModel>();
        services.AddSingleton<HardwareDiagnosticsViewModel>();
        services.AddSingleton<ShellViewModel>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
        services.AddTransient<HardwareDiagnosticsWindow>();

        // System Info (SystemInfoService registered in Infrastructure with shared HardwareSession)
        services.AddSingleton<SystemInfoViewModel>();
        services.AddTransient<SystemInfoWindow>();

        return services;
    }
}
