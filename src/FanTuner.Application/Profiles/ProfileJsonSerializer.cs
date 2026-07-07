using System.Text.Json;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Profiles;

public static class ProfileJsonSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static string ExportProfile(ControlProfile profile)
    {
        var normalized = ProfileConfigurationNormalizer.NormalizeProfile(CloneProfile(profile));
        var envelope = new ProfileExportEnvelope(
            ProfileConfigurationNormalizer.CurrentSchemaVersion,
            normalized);

        return JsonSerializer.Serialize(envelope, JsonOptions);
    }

    public static ControlProfile ImportProfile(string json)
    {
        var envelope = JsonSerializer.Deserialize<ProfileExportEnvelope>(json, JsonOptions)
            ?? throw new InvalidOperationException("无法解析 Profile JSON");

        if (envelope.Profile is null)
            throw new InvalidOperationException("Profile JSON 缺少 profile 字段");

        envelope.Profile.IsActive = false;
        return ProfileConfigurationNormalizer.NormalizeProfile(envelope.Profile);
    }

    public static FanCurve CloneCurve(FanCurve source) => CloneProfile(new ControlProfile
    {
        FanCurves = [source]
    }).FanCurves[0];

    public static ControlProfile CloneProfile(ControlProfile source)
    {
        var json = JsonSerializer.Serialize(source, JsonOptions);
        return JsonSerializer.Deserialize<ControlProfile>(json, JsonOptions)
            ?? throw new InvalidOperationException("无法复制 Profile");
    }

    private sealed class ProfileExportEnvelope
    {
        public ProfileExportEnvelope()
        {
        }

        public ProfileExportEnvelope(int schemaVersion, ControlProfile profile)
        {
            SchemaVersion = schemaVersion;
            Profile = profile;
        }

        public int SchemaVersion { get; set; }
        public ControlProfile? Profile { get; set; }
    }
}
