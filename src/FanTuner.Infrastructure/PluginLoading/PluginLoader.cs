using FanTuner.HAL.Abstractions;
using System.Reflection;
using System.Runtime.Loader;

namespace FanTuner.Infrastructure.PluginLoading;

public sealed class PluginLoader
{
    private readonly string _pluginDirectory;

    public PluginLoader(string pluginDirectory)
    {
        _pluginDirectory = pluginDirectory;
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
                    if (Activator.CreateInstance(type) is IFanTunerPlugin plugin)
                    {
                        var result = await plugin.InitializeAsync(cancellationToken);
                        if (result.Success)
                            plugins.Add(plugin);
                    }
                }
            }
            catch
            {
                // Skip invalid plugin assemblies.
            }
        }

        return plugins;
    }
}
