using System.Globalization;

namespace HomeUtilities.Core.TestMode;

/// <summary>Whether this run is a timing run (T-060).</summary>
public static class PerfRule
{
    public const int DefaultRepeat = 5;
    public const int MaxRepeat = 50;

    /// <summary>
    /// How often each step is run, or null when nothing is measured. Only test mode can be measured: in normal mode the value
    /// is ignored, so neither the counters nor the runner exist.
    /// </summary>
    /// <param name="mode">The data mode of this run.</param>
    /// <param name="value">The value of <c>HOMEUTILITIES_TEST_PERF</c>: the repeat count.</param>
    public static int? Repeat(DataModeKind mode, string? value) =>
        mode == DataModeKind.Test
        && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var repeat)
        && repeat is > 0 and <= MaxRepeat
            ? repeat
            : null;
}
