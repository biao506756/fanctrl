using FanTuner.Application.Policies;
using FanTuner.Application.Profiles;
using FanTuner.Domain.Entities;
using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application;

public sealed class ProfileManager
{
    private readonly IProfilePersistence _persistence;
    private readonly List<ControlProfile> _profiles = [];
    private ControlProfile _activeProfile;

    public ProfileManager(IProfilePersistence persistence)
    {
        _persistence = persistence;
        _activeProfile = ProfileConfigurationNormalizer.CreateDefaultProfile();
        _profiles.Add(_activeProfile);
    }

    public IReadOnlyList<ControlProfile> Profiles => _profiles;

    public ControlProfile GetActiveProfile() => _activeProfile;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var data = ProfileConfigurationNormalizer.Normalize(await _persistence.LoadAsync(cancellationToken));
        _profiles.Clear();
        _profiles.AddRange(data.Profiles);
        SetActiveProfile(data.ActiveProfileName);
    }

    public async Task PersistAsync(CancellationToken cancellationToken = default)
    {
        var schemaVersion = _profiles.Any(p => p.ChannelPolicies.Count > 0)
            ? ProfileConfigurationNormalizer.CurrentSchemaVersion
            : ProfileConfigurationNormalizer.LegacySchemaVersion;

        var data = ProfileConfigurationNormalizer.Normalize(new ProfileStoreData(
            _profiles,
            _activeProfile.Name,
            schemaVersion));

        await _persistence.SaveAsync(data, cancellationToken);
    }

    public void EnsureChannelPolicies(IEnumerable<Fan> fans)
    {
        var changed = false;
        foreach (var fan in fans.Where(f => f.IsControllable && !f.IsGpu))
        {
            var channelId = FanChannelIds.Format(fan.ControllerId, fan.Index);
            if (_activeProfile.ChannelPolicies.Any(p =>
                    p.ChannelId.Equals(channelId, StringComparison.OrdinalIgnoreCase)))
                continue;

            var role = fan.Role;
            if (role == FanRole.Other && fan.IsPump)
                role = FanRole.Pump;

            _activeProfile.ChannelPolicies.Add(DefaultFanPolicyFactory.CreateForRole(
                fan.ControllerId,
                fan.Index,
                string.IsNullOrWhiteSpace(fan.DisplayName) ? fan.Name : fan.DisplayName,
                role,
                _activeProfile));

            changed = true;
        }

        if (changed)
        {
            foreach (var policy in _activeProfile.ChannelPolicies)
                DefaultFanPolicyFactory.Normalize(policy);
        }
    }

    public void SyncGlobalControlToChannels()
    {
        if (_activeProfile.ChannelPolicies.Count == 0)
            return;

        var legacyCurve = _activeProfile.FanCurves.FirstOrDefault() ?? DefaultFanCurves.CreateBalancedCurve();

        foreach (var policy in _activeProfile.ChannelPolicies)
        {
            if (policy.Role is FanRole.Pump)
                continue;

            policy.Mode = _activeProfile.Mode;
            policy.ManualDuty = _activeProfile.ManualDuty;
            policy.Curve = ProfileJsonSerializer.CloneCurve(legacyCurve);

            DefaultFanPolicyFactory.Normalize(policy);
        }
    }

    public FanChannelPolicy? GetChannelPolicy(string channelId)
        => _activeProfile.ChannelPolicies.FirstOrDefault(p =>
            p.ChannelId.Equals(channelId, StringComparison.OrdinalIgnoreCase));

    public void UpdateChannelPolicy(FanChannelPolicy updated)
    {
        var index = _activeProfile.ChannelPolicies.FindIndex(p =>
            p.ChannelId.Equals(updated.ChannelId, StringComparison.OrdinalIgnoreCase));

        DefaultFanPolicyFactory.Normalize(updated);

        if (index >= 0)
            _activeProfile.ChannelPolicies[index] = updated;
        else
            _activeProfile.ChannelPolicies.Add(updated);
    }

    public void SetActiveProfile(string name)
    {
        var profile = _profiles.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (profile is null)
            return;

        foreach (var p in _profiles)
            p.IsActive = false;

        profile.IsActive = true;
        _activeProfile = profile;
    }

    public void AddProfile(ControlProfile profile)
    {
        _profiles.Add(ProfileConfigurationNormalizer.NormalizeProfile(profile));
    }

    public bool TryCreateProfile(string name, ProfilePresetKind preset, out string? error)
    {
        error = null;
        var trimmed = name.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            error = "Profile 名称不能为空";
            return false;
        }

        if (_profiles.Any(p => p.Name.Equals(trimmed, StringComparison.OrdinalIgnoreCase)))
        {
            error = "已存在同名 Profile";
            return false;
        }

        var profile = ProfilePresets.Create(preset, trimmed);
        profile.IsActive = false;
        ApplyPumpFixedPreset(profile, preset);
        AddProfile(profile);
        return true;
    }

    public bool TryDuplicateProfile(string sourceName, string newName, out string? error)
    {
        error = null;
        var source = _profiles.FirstOrDefault(p =>
            p.Name.Equals(sourceName, StringComparison.OrdinalIgnoreCase));
        if (source is null)
        {
            error = "找不到源 Profile";
            return false;
        }

        var trimmed = newName.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            error = "Profile 名称不能为空";
            return false;
        }

        if (_profiles.Any(p => p.Name.Equals(trimmed, StringComparison.OrdinalIgnoreCase)))
        {
            error = "已存在同名 Profile";
            return false;
        }

        var clone = ProfileJsonSerializer.CloneProfile(source);
        clone.Name = trimmed;
        clone.IsActive = false;
        AddProfile(clone);
        return true;
    }

    public bool TryRemoveProfile(string name, out string? error)
    {
        error = null;
        if (_profiles.Count <= 1)
        {
            error = "至少需要保留一个 Profile";
            return false;
        }

        var profile = _profiles.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (profile is null)
        {
            error = "找不到 Profile";
            return false;
        }

        var wasActive = profile.IsActive;
        _profiles.Remove(profile);

        if (wasActive)
            SetActiveProfile(_profiles[0].Name);

        return true;
    }

    public async Task<bool> TrySwitchActiveProfileAsync(string name, CancellationToken cancellationToken = default)
    {
        if (_profiles.All(p => !p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            return false;

        SetActiveProfile(name);
        await PersistAsync(cancellationToken);
        return true;
    }

    public string ExportProfile(string name)
    {
        var profile = _profiles.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("找不到 Profile");

        return ProfileJsonSerializer.ExportProfile(profile);
    }

    public bool TryImportProfile(string json, out string? error)
    {
        error = null;
        try
        {
            var profile = ProfileJsonSerializer.ImportProfile(json);
            profile.Name = EnsureUniqueName(profile.Name);
            profile.IsActive = false;
            AddProfile(profile);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public string EnsureUniqueName(string baseName)
    {
        var trimmed = string.IsNullOrWhiteSpace(baseName) ? "Profile" : baseName.Trim();
        if (_profiles.All(p => !p.Name.Equals(trimmed, StringComparison.OrdinalIgnoreCase)))
            return trimmed;

        for (var i = 2; i < 100; i++)
        {
            var candidate = $"{trimmed} ({i})";
            if (_profiles.All(p => !p.Name.Equals(candidate, StringComparison.OrdinalIgnoreCase)))
                return candidate;
        }

        return $"{trimmed} ({Guid.NewGuid():N})"[..32];
    }

    public void UpdateManualDuty(byte duty)
    {
        _activeProfile.ManualDuty = Math.Clamp(duty, (byte)20, (byte)100);
        SyncGlobalControlToChannels();
    }

    public void UpdateMode(ControlMode mode)
    {
        _activeProfile.Mode = mode;
        SyncGlobalControlToChannels();
    }

    public void UpdateGlobalCurve(FanCurve curve)
    {
        if (_activeProfile.FanCurves.Count == 0)
            _activeProfile.FanCurves.Add(curve);
        else
            _activeProfile.FanCurves[0] = curve;
    }

    private static void ApplyPumpFixedPreset(ControlProfile profile, ProfilePresetKind preset)
    {
        if (preset != ProfilePresetKind.PumpFixed)
            return;

        foreach (var policy in profile.ChannelPolicies.Where(p => p.Role == FanRole.Pump))
        {
            policy.Mode = ControlMode.Manual;
            policy.ManualDuty = DefaultFanPolicyFactory.PumpDefaultManualDuty;
            policy.MinimumDuty = DefaultFanPolicyFactory.PumpMinimumDuty;
            DefaultFanPolicyFactory.Normalize(policy);
        }
    }
}
