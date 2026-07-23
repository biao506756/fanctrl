using FanTuner.Application;
using FanTuner.Application.ControlLoop;
using FanTuner.Application.History;
using FanTuner.Application.Policies;
using FanTuner.Application.Profiles;
using FanTuner.HAL;
using FanTuner.HAL.Abstractions;
using FanTuner.HAL.SystemInfo;
using FanTuner.Infrastructure.Persistence;
using FanTuner.Infrastructure.PluginLoading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NLog.Extensions.Logging;

namespace FanTuner.Infrastructure;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddFanTunerInfrastructure(this IServiceCollection services, string appDataPath)
    {
        var configPath = Path.Combine(appDataPath, "config.json");
        var pluginPath = Path.Combine(appDataPath, "plugins");
        var logPath = Path.Combine(appDataPath, "logs");

        Directory.CreateDirectory(appDataPath);
        Directory.CreateDirectory(pluginPath);
        Directory.CreateDirectory(logPath);

        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.SetMinimumLevel(LogLevel.Information);
            builder.AddNLog();
        });

        services.AddSingleton<IConfigRepository>(_ => new JsonConfigRepository(configPath));
        services.AddSingleton<IProfilePersistence, ProfilePersistenceService>();
        services.AddSingleton<IPluginLoader>(provider =>
            new PluginLoader(pluginPath, provider.GetService<ILogger<PluginLoader>>()));
        services.AddSingleton<IHardwareSession>(provider =>
            new HardwareSession(
                provider.GetRequiredService<IPluginLoader>(),
                provider.GetService<ILogger<HardwareSession>>()));
        services.AddSingleton<SystemInfoService>();
        services.AddSingleton<ProfileManager>();
        services.AddSingleton<SafetyPolicy>();
        services.AddSingleton<PumpSafetyPolicy>();
        services.AddSingleton<SafetyDiagnosticsBuilder>();
        services.AddSingleton<HardwareCapabilityEvaluator>();
        services.AddSingleton<TelemetrySampler>();
        services.AddSingleton<ControlPolicyEngine>();
        services.AddSingleton<FanActuator>();
        services.AddSingleton<ControlStateBuilder>();
        services.AddSingleton<TelemetryHistoryBuffer>();
        services.AddSingleton<ControlEngine>();

        return services;
    }
}
