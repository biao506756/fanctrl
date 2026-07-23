using FanTuner.HAL.Abstractions;
using Microsoft.Extensions.Logging;
using System.Reflection;
using System.Runtime.Loader;

namespace FanTuner.Infrastructure.PluginLoading;

public sealed class PluginLoader : IPluginLoader
{
    private readonly string _pluginDirectory;
    private readonly ILogger<PluginLoader> _logger;

    public PluginLoader(string pluginDirectory, ILogger<PluginLoader>? logger = null)
    {
        _pluginDirectory = pluginDirectory;
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<PluginLoader>.Instance;
    }

    public async Task<IReadOnlyList<IFanTunerPlugin>> LoadPluginsAsync(CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_pluginDirectory))
            return [];

        var plugins = new List<IFanTunerPlugin>();

        foreach (var dll in Directory.EnumerateFiles(_pluginDirectory, "FanTuner.Plugins.*.dll"))
        {
            try
            {
                var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(dll);
                var pluginTypes = assembly.GetTypes()
                    .Where(t => typeof(IFanTunerPlugin).IsAssignableFrom(t) && t is { IsAbstract: false, IsInterface: false });

                foreach (var type in pluginTypes)
                {
                    if (Activator.CreateInstance(type) is not IFanTunerPlugin plugin)
                    {
                        _logger.LogWarning(
                            "Plugin type {Type} in {Dll} could not be instantiated as IFanTunerPlugin",
                            type.FullName,
                            dll);
                        continue;
                    }

                    var result = await plugin.InitializeAsync(cancellationToken);
                    if (result.Success)
                    {
                        plugins.Add(plugin);
                        _logger.LogInformation("Loaded plugin {Name} v{Version} from {Dll}", plugin.Name, plugin.Version, dll);
                    }
                    else
                    {
                        _logger.LogWarning(
                            "Plugin {Name} from {Dll} failed to initialize: {Error}",
                            plugin.Name,
                            dll,
                            result.ErrorMessage ?? "(no message)");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load plugin assembly: {Dll}", dll);
            }
        }

        return plugins;
    }
}
