using FanTuner.Domain.Services;

namespace FanTuner.Presentation.Models;

public sealed record ProfilePresetOption(ProfilePresetKind Kind, string Title)
{
    public static IReadOnlyList<ProfilePresetOption> All { get; } =
        ProfilePresets.All.Select(k => new ProfilePresetOption(k, ProfilePresets.GetDisplayName(k))).ToList();
}
