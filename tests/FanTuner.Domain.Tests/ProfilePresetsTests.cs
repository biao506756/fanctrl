using FanTuner.Domain.Services;
using System.Text.Json;

namespace FanTuner.Domain.Tests;

public sealed class ProfilePresetsTests
{
    [Theory]
    [InlineData(ProfilePresetKind.Quiet, "安静自动")]
    [InlineData(ProfilePresetKind.Balanced, "普通自动")]
    [InlineData(ProfilePresetKind.Performance, "性能自动")]
    public void DisplayName_uses_the_product_auto_mode_labels(ProfilePresetKind preset, string expected)
    {
        Assert.Equal(expected, ProfilePresets.GetDisplayName(preset));
    }

    [Fact]
    public void Smart_preset_enables_the_smart_airflow_profile_behavior()
    {
        var smart = (ProfilePresetKind)Enum.Parse(typeof(ProfilePresetKind), "Smart");

        var profile = ProfilePresets.Create(smart, "智能自动");
        var serialized = JsonSerializer.SerializeToDocument(profile);

        Assert.True(serialized.RootElement.GetProperty("UseSmartAirflow").GetBoolean());
        Assert.Equal("智能自动", ProfilePresets.GetDisplayName(smart));
    }
}
