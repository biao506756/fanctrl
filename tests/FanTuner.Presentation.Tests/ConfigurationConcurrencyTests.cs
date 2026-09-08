using FanTuner.Application.Profiles;
using FanTuner.Domain.ValueObjects;
using FanTuner.Infrastructure.Persistence;
using FanTuner.Presentation.Services;
using Microsoft.Extensions.Logging.Abstractions;
using System.IO;

namespace FanTuner.Presentation.Tests;

public sealed class ConfigurationConcurrencyTests
{
    [Fact]
    public async Task Concurrent_profile_and_window_saves_keep_both_sets_of_values()
    {
        var directory = Path.Combine(Path.GetTempPath(), "FanTuner-tests", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "config.json");
        try
        {
            var profiles = new ProfilePersistenceService(new JsonConfigRepository(path),
                NullLogger<ProfilePersistenceService>.Instance);
            var settings = new AppSettingsService(new JsonConfigRepository(path))
            { OverlayVisible = true, OverlayLeft = 456, OverlayTop = 789 };

            await Task.WhenAll(Enumerable.Range(0, 15).SelectMany(i => new[]
            {
                profiles.SaveAsync(new ProfileStoreData([new ControlProfile { Name = "自用" }],
                    "自用", ProfileConfigurationNormalizer.CurrentSchemaVersion)),
                settings.SaveAsync()
            }));

            var saved = await new JsonConfigRepository(path).LoadAsync();
            Assert.Equal("自用", saved.ActiveProfileName);
            Assert.Single(saved.Profiles);
            Assert.True(saved.OverlayVisible);
            Assert.Equal(456, saved.OverlayLeft);
            Assert.Equal(789, saved.OverlayTop);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }
}
