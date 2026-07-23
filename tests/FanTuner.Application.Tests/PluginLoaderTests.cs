using FanTuner.Infrastructure.PluginLoading;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;

namespace FanTuner.Application.Tests;

public sealed class PluginLoaderTests
{
    [Fact]
    public async Task LoadPluginsAsync_missing_directory_returns_empty()
    {
        var dir = Path.Combine(Path.GetTempPath(), "FanTunerPluginsMissing_" + Guid.NewGuid().ToString("N"));
        var loader = new PluginLoader(dir);

        var plugins = await loader.LoadPluginsAsync();

        Assert.Empty(plugins);
    }

    [Fact]
    public async Task LoadPluginsAsync_invalid_dll_logs_warning()
    {
        var dir = Path.Combine(Path.GetTempPath(), "FanTunerPluginsBad_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var dllPath = Path.Combine(dir, "FanTuner.Plugins.Broken.dll");
        await File.WriteAllTextAsync(dllPath, "not-a-real-assembly");

        var logger = new CollectingLogger();
        var loader = new PluginLoader(dir, logger);

        try
        {
            var plugins = await loader.LoadPluginsAsync();

            Assert.Empty(plugins);
            Assert.Contains(logger.Entries, e =>
                e.Level == LogLevel.Warning &&
                e.Message.Contains("Failed to load plugin assembly", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private sealed class CollectingLogger : ILogger<PluginLoader>
    {
        public ConcurrentBag<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entries.Add((logLevel, formatter(state, exception)));
        }
    }
}
