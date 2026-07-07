namespace FanTuner.Application.Profiles;

public interface IProfilePersistence
{
    Task<ProfileStoreData> LoadAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(ProfileStoreData data, CancellationToken cancellationToken = default);
}

public sealed record ProfileStoreData(
    IReadOnlyList<Domain.ValueObjects.ControlProfile> Profiles,
    string ActiveProfileName,
    int SchemaVersion);
