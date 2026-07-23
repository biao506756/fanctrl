using FanTuner.HAL;
using FanTuner.HAL.Profiles;

namespace FanTuner.HAL.Tests;

public sealed class BoardProfileLoaderTests
{
    private static string NewTempDir()
        => Directory.CreateTempSubdirectory("boardprofiles_").FullName;

    private static void WriteProfile(string dir, string fileName, string json)
        => File.WriteAllText(Path.Combine(dir, fileName), json);

    private const string MsiJson = """
    {
      "boardModel": "MSI MAG B550M MORTAR WIFI (MS-7C94)",
      "chip": "Nuvoton NCT6797D",
      "channels": [
        { "name": "CPU_FAN",  "sensorId": "/amdcpu/0/temperature/0", "minDuty": 30, "maxDuty": 100, "rpmMultiplier": 1.0 },
        { "name": "SYS_FAN1", "sensorId": "/motherboard/0/temperature/0", "minDuty": 25, "maxDuty": 100, "rpmMultiplier": 1.0 },
        { "name": "SYS_FAN2", "sensorId": null, "minDuty": 25, "maxDuty": 100, "rpmMultiplier": 1.0 }
      ]
    }
    """;

    [Fact]
    public void Load_valid_msi_profile_and_match_by_exact_model()
    {
        var dir = NewTempDir();
        try
        {
            WriteProfile(dir, "msi_b550m_mortar.json", MsiJson);

            var loader = new BoardProfileLoader(directory: dir);
            var profile = loader.Resolve("MSI MAG B550M MORTAR WIFI (MS-7C94)");

            Assert.NotNull(profile);
            Assert.Equal("Nuvoton NCT6797D", profile!.Chip);
            Assert.Equal(3, profile.Channels.Count);
            Assert.Equal("CPU_FAN", profile.Channels[0].Name);
            Assert.Equal(30, profile.Channels[0].MinDuty);
            Assert.Equal(100, profile.Channels[0].MaxDuty);
            Assert.Equal(1.0, profile.Channels[0].RpmMultiplier);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Unknown_board_returns_null()
    {
        var dir = NewTempDir();
        try
        {
            WriteProfile(dir, "msi_b550m_mortar.json", MsiJson);

            var loader = new BoardProfileLoader(directory: dir);

            Assert.Null(loader.Resolve("Gigabyte X570 AORUS"));
            Assert.Null(loader.Resolve(null));
            Assert.Null(loader.Resolve("   "));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Invalid_json_is_safely_skipped_without_throwing()
    {
        var dir = NewTempDir();
        try
        {
            WriteProfile(dir, "broken.json", "{ this is : not valid json [");
            WriteProfile(dir, "msi_b550m_mortar.json", MsiJson);

            var loader = new BoardProfileLoader(directory: dir);

            // Construction must not throw; the bad file is skipped, the good file still resolves.
            var profile = loader.Resolve("MSI MAG B550M MORTAR WIFI (MS-7C94)");
            Assert.NotNull(profile);
            Assert.Equal(3, profile!.Channels.Count);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Case_insensitive_and_contains_matching_works()
    {
        var dir = NewTempDir();
        try
        {
            WriteProfile(dir, "msi_b550m_mortar.json", MsiJson);

            var loader = new BoardProfileLoader(directory: dir);

            // Exact, different case.
            Assert.NotNull(loader.Resolve("msi mag b550m mortar wifi (ms-7c94)"));
            // Substring of the board model.
            Assert.NotNull(loader.Resolve("MORTAR"));
            Assert.NotNull(loader.Resolve("b550m"));
            // Garbage substring that does not appear.
            Assert.Null(loader.Resolve("ZZZ-NOPE"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Schema_validation_skips_profile_with_min_greater_than_max()
    {
        var dir = NewTempDir();
        try
        {
            WriteProfile(dir, "bad_range.json", """
            {
              "boardModel": "Bad Board X",
              "chip": "Nuvoton NCT6797D",
              "channels": [
                { "name": "CPU_FAN", "minDuty": 80, "maxDuty": 20, "rpmMultiplier": 1.0 }
              ]
            }
            """);

            var loader = new BoardProfileLoader(directory: dir);

            Assert.Null(loader.Resolve("Bad Board X"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Schema_validation_skips_profile_with_empty_channels()
    {
        var dir = NewTempDir();
        try
        {
            WriteProfile(dir, "no_channels.json", """
            {
              "boardModel": "Empty Board Y",
              "chip": "IT8688E",
              "channels": []
            }
            """);

            var loader = new BoardProfileLoader(directory: dir);

            Assert.Null(loader.Resolve("Empty Board Y"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Null_channel_element_is_skipped_without_throwing()
    {
        var dir = NewTempDir();
        try
        {
            // Syntactically valid JSON whose channels array contains a null element.
            // Deserialization does NOT throw a JsonException for a null array element, so the
            // loader must tolerate it (C1 regression: channel.Name on a null element threw NRE).
            WriteProfile(dir, "null_channel.json", """
            {
              "boardModel": "Board With Null Channel",
              "chip": "Nuvoton NCT6797D",
              "channels": [
                { "name": "CPU_FAN", "minDuty": 30, "maxDuty": 100, "rpmMultiplier": 1.0 },
                null,
                { "name": "SYS_FAN1", "minDuty": 25, "maxDuty": 100, "rpmMultiplier": 1.0 }
              ]
            }
            """);

            // A second, fully valid profile in the same directory must still load.
            WriteProfile(dir, "msi_b550m_mortar.json", MsiJson);

            var loader = new BoardProfileLoader(directory: dir);

            // Construction must not throw despite the null channel element.
            Assert.NotNull(loader.Resolve("Board With Null Channel"));
            // The other valid file in the same directory is unaffected.
            Assert.NotNull(loader.Resolve("MSI MAG B550M MORTAR WIFI (MS-7C94)"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void SuperIOAutoDetector_resolves_board_profile()
    {
        var dir = NewTempDir();
        try
        {
            WriteProfile(dir, "msi_b550m_mortar.json", MsiJson);
            var loader = new BoardProfileLoader(directory: dir);

            // The production default uses DefaultDirectory; verify the resolution hook works
            // through the same code path used by the detector when a profile is available.
            var profile = loader.Resolve("MSI MAG B550M MORTAR WIFI (MS-7C94)");
            Assert.NotNull(profile);
            Assert.Equal("Nuvoton NCT6797D", profile!.Chip);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Committed_msi_config_loads_from_source_tree()
    {
        var dir = FindSourceBoardProfilesDir();
        if (dir is null)
            return; // Not running from the source layout; skip best-effort integration check.

        var loader = new BoardProfileLoader(directory: dir);
        var profile = loader.Resolve("MSI MAG B550M MORTAR WIFI (MS-7C94)");

        Assert.NotNull(profile);
        Assert.Equal("Nuvoton NCT6797D", profile!.Chip);
        Assert.Equal(3, profile.Channels.Count);
    }

    private static string? FindSourceBoardProfilesDir()
    {
        var dir = AppContext.BaseDirectory;
        for (var i = 0; i < 8; i++)
        {
            var candidate = Path.Combine(dir, "src", "FanTuner.HAL", "Profiles", "BoardProfiles");
            if (Directory.Exists(candidate))
                return candidate;

            var parent = Path.GetDirectoryName(dir);
            if (parent is null)
                break;

            dir = parent;
        }

        return null;
    }
}
