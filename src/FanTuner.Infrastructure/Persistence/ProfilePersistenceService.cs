using FanTuner.Application.Profiles;
using Microsoft.Extensions.Logging;

namespace FanTuner.Infrastructure.Persistence;

public sealed class ProfilePersistenceService : IProfilePersistence
{
    private readonly IConfigRepository _configRepository;
    private readonly ILogger<ProfilePersistenceService> _logger;

    public ProfilePersistenceService(IConfigRepository configRepository, ILogger<ProfilePersistenceService> logger)
    {
        _configRepository = configRepository;
        _logger = logger;
    }

    public async Task<ProfileStoreData> LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configRepository.LoadAsync(cancellationToken);
            return ProfileConfigurationNormalizer.Normalize(new ProfileStoreData(
                config.Profiles,
                config.ActiveProfileName,
                config.SchemaVersion));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load profiles from config; using defaults");
            return ProfileConfigurationNormalizer.Normalize(new ProfileStoreData([], "Default", 0));
        }
    }

    public async Task SaveAsync(ProfileStoreData data, CancellationToken cancellationToken = default)
    {
        var normalized = ProfileConfigurationNormalizer.Normalize(data);
        var config = await _configRepository.LoadAsync(cancellationToken);
        config.SchemaVersion = normalized.SchemaVersion;
        config.Profiles = normalized.Profiles.ToList();
        config.ActiveProfileName = normalized.ActiveProfileName;
        await _configRepository.SaveAsync(config, cancellationToken);
    }
}
