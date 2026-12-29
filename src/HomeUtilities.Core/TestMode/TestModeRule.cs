namespace HomeUtilities.Core.TestMode;

/// <summary>Where the app keeps its data in this run.</summary>
public enum DataModeKind
{
    /// <summary>The user's real data folder.</summary>
    Normal,

    /// <summary>A separate test folder, without sync.</summary>
    Test,

    /// <summary>The app must not start; it never falls back to the real data.</summary>
    Refuse,
}

/// <summary>The decision of <see cref="TestModeRule"/>: the test folder for <see cref="DataModeKind.Test"/>, the reason for <see cref="DataModeKind.Refuse"/>.</summary>
public sealed record DataMode(DataModeKind Kind, string? Folder = null, string? Reason = null);

/// <summary>
/// Decides between the real data and test mode (T-059). Plain string work with Windows path rules and no file access, so
/// it runs in the tests on any system. Links (junctions) and 8.3 short names are not resolved.
/// </summary>
public static class TestModeRule
{
    /// <param name="value">The value of <c>HOMEUTILITIES_TEST_DATA</c>; null when the variable is not set.</param>
    /// <param name="testOnlyBuild">The build may only run in test mode.</param>
    /// <param name="realDataFolder">The folder that holds the real data.</param>
    public static DataMode Decide(string? value, bool testOnlyBuild, string realDataFolder)
    {
        if (value is null)
        {
            return testOnlyBuild
                ? Refuse("this is a test-only build (testonly.marker) and HOMEUTILITIES_TEST_DATA is not set")
                : new DataMode(DataModeKind.Normal);
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            return Refuse("HOMEUTILITIES_TEST_DATA is empty");
        }

        if (Normalize(value) is not { } folder)
        {
            return Refuse($"HOMEUTILITIES_TEST_DATA is not an absolute path on a drive: '{value}'");
        }

        if (Normalize(realDataFolder) is not { } real)
        {
            return Refuse($"the real data folder is not known: '{realDataFolder}'");
        }

        if (IsSameOrInside(folder, real) || IsSameOrInside(real, folder))
        {
            return Refuse($"HOMEUTILITIES_TEST_DATA is, lies inside or contains the real data folder: '{value}'");
        }

        return new DataMode(DataModeKind.Test, folder);
    }

    private static DataMode Refuse(string reason) => new(DataModeKind.Refuse, Reason: reason);

    // "C:\a\b" without a trailing separator ("C:\" for a drive root), or null when the path is not "<letter>:\...".
    // Network and device paths (\\server\share, \\?\...) are refused: they can name the real folder in another way.
    private static string? Normalize(string path)
    {
        if (path.Length < 3 || !char.IsAsciiLetter(path[0]) || path[1] != ':' || !IsSeparator(path[2]))
        {
            return null;
        }

        var segments = new List<string>();
        foreach (var part in path[3..].Split('\\', '/'))
        {
            if (part == "..")
            {
                if (segments.Count > 0)
                {
                    segments.RemoveAt(segments.Count - 1);
                }

                continue;
            }

            // Windows ignores trailing dots and spaces of a name: "Data." is the folder "Data".
            var name = part.TrimEnd('.', ' ');
            if (name.Length > 0)
            {
                segments.Add(name);
            }
        }

        return $"{char.ToUpperInvariant(path[0])}:\\{string.Join('\\', segments)}";
    }

    private static bool IsSeparator(char c) => c is '\\' or '/';

    private static bool IsSameOrInside(string path, string parent) =>
        string.Equals(path, parent, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(parent.EndsWith('\\') ? parent : parent + '\\', StringComparison.OrdinalIgnoreCase);
}
