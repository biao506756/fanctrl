using System.Text.Json;
using System.Text.Json.Serialization;
using FanTuner.HAL.Profiles;
using Microsoft.Extensions.Logging;

namespace FanTuner.HAL;

/// <summary>
/// Loads board fan profiles from JSON files in <c>Profiles/BoardProfiles/*.json</c>.
/// Designed to be fail-safe: a malformed or schema-invalid file is logged and skipped — never thrown.
/// </summary>
public sealed class BoardProfileLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        // Board JSON expresses roles as strings (e.g. "Cpu"/"Chassis"); accept them case-insensitively.
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly Lazy<BoardProfileLoader> LazyDefault = new(() => new BoardProfileLoader());

    /// <summary>Conventional on-disk location, relative to the application base directory.</summary>
    public static string DefaultDirectory { get; set; } =
        Path.Combine(AppContext.BaseDirectory, "Profiles", "BoardProfiles");

    private readonly ILogger<BoardProfileLoader>? _logger;
    private readonly IReadOnlyDictionary<string, BoardProfile> _profiles;

    /// <summary>Lazily-initialized singleton scanning <see cref="DefaultDirectory"/>.</summary>
    public static BoardProfileLoader Default => LazyDefault.Value;

    /// <summary>Static convenience that resolves against <see cref="Default"/>.</summary>
    public static BoardProfile? TryGet(string? boardModel) => Default.Resolve(boardModel);

    /// <summary>
    /// Creates a loader. When <paramref name="directory"/> is omitted, <see cref="DefaultDirectory"/> is scanned.
    /// </summary>
    public BoardProfileLoader(ILogger<BoardProfileLoader>? logger = null, string? directory = null)
    {
        _logger = logger;
        _profiles = LoadFrom(directory ?? DefaultDirectory, logger);
    }

    /// <summary>
    /// Resolves a board profile by fuzzy match — case-insensitive equality first, then substring (contains) match.
    /// Returns <c>null</c> when nothing matches, so the caller can fall back to LHM auto-detection.
    /// </summary>
    public BoardProfile? Resolve(string? boardModel)
    {
        if (string.IsNullOrWhiteSpace(boardModel))
            return null;

        var key = boardModel.Trim();
        var lowerKey = key.ToLowerInvariant();

        foreach (var (model, profile) in _profiles)
            if (model.Equals(lowerKey, StringComparison.OrdinalIgnoreCase))
                return profile;

        foreach (var (model, profile) in _profiles)
        {
            if (lowerKey.Contains(model, StringComparison.OrdinalIgnoreCase)
                || model.Contains(lowerKey, StringComparison.OrdinalIgnoreCase))
                return profile;
        }

        return null;
    }

    private static IReadOnlyDictionary<string, BoardProfile> LoadFrom(string directory, ILogger<BoardProfileLoader>? logger)
    {
        var result = new Dictionary<string, BoardProfile>(StringComparer.OrdinalIgnoreCase);

        if (!Directory.Exists(directory))
            return result;

        foreach (var file in Directory.EnumerateFiles(directory, "*.json", SearchOption.TopDirectoryOnly))
        {
            try
            {
                var text = File.ReadAllText(file);
                if (!TryParse(text, out var profile, logger, file) || profile is null)
                    continue;

                var key = profile.BoardModel.Trim().ToLowerInvariant();
                if (result.ContainsKey(key))
                {
                    logger?.LogWarning(
                        "Duplicate board profile '{Board}' in {File}; keeping first occurrence.",
                        profile.BoardModel, file);
                    continue;
                }

                result[key] = profile;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger?.LogWarning(ex, "Could not read board profile file {File}; skipping.", file);
            }
        }

        return result;
    }

    private static bool TryParse(
        string text,
        out BoardProfile? profile,
        ILogger<BoardProfileLoader>? logger,
        string file)
    {
        profile = null;

        BoardProfile? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<BoardProfile>(text, JsonOptions);
        }
        catch (JsonException ex)
        {
            logger?.LogWarning(ex, "Invalid board profile JSON in {File}; skipping.", file);
            return false;
        }

        if (parsed is null)
        {
            logger?.LogWarning("Board profile in {File} deserialized to null; skipping.", file);
            return false;
        }

        if (string.IsNullOrWhiteSpace(parsed.BoardModel))
        {
            logger?.LogWarning("Board profile in {File} is missing 'boardModel'; skipping.", file);
            return false;
        }

        if (parsed.Channels is null || parsed.Channels.Count == 0)
        {
            logger?.LogWarning("Board profile '{Board}' in {File} has no channels; skipping.",
                parsed.BoardModel, file);
            return false;
        }

        try
        {
            foreach (var channel in parsed.Channels)
            {
                if (channel is null)
                    continue;

                if (string.IsNullOrWhiteSpace(channel.Name))
                {
                    logger?.LogWarning("Board profile '{Board}' in {File} has a channel with no name; skipping.",
                        parsed.BoardModel, file);
                    return false;
                }

                if (channel.MinDuty > channel.MaxDuty)
                {
                    logger?.LogWarning(
                        "Board profile '{Board}' channel '{Channel}' has MinDuty ({Min}) > MaxDuty ({Max}) in {File}; skipping.",
                        parsed.BoardModel, channel.Name, channel.MinDuty, channel.MaxDuty, file);
                    return false;
                }

                if (channel.MaxDuty > 100)
                {
                    logger?.LogWarning(
                        "Board profile '{Board}' channel '{Channel}' has MaxDuty ({Max}) > 100 in {File}; skipping.",
                        parsed.BoardModel, channel.Name, channel.MaxDuty, file);
                    return false;
                }

                if (channel.RpmMultiplier <= 0)
                {
                    logger?.LogWarning(
                        "Board profile '{Board}' channel '{Channel}' has non-positive RpmMultiplier ({Mult}) in {File}; skipping.",
                        parsed.BoardModel, channel.Name, channel.RpmMultiplier, file);
                    return false;
                }
            }
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Unexpected error validating board profile '{Board}' in {File}; skipping.",
                parsed.BoardModel, file);
            return false;
        }

        profile = parsed;
        return true;
    }
}
