using System.Globalization;
using System.Text;

namespace HomeUtilities.Core.TestMode;

/// <summary>One measured run of one step.</summary>
/// <param name="ReadyMs">From just before the action until the page was loaded and two frames were rendered.</param>
/// <param name="BlockMs">The longest time the UI thread did not answer.</param>
/// <param name="Sql">SQL commands of the step.</param>
/// <param name="Contexts">Database contexts opened in the step.</param>
public sealed record PerfSample(double ReadyMs, double BlockMs, int Sql, int Contexts);

/// <summary>A step with all its runs, in order; <paramref name="Error"/> says why it (partly) failed.</summary>
public sealed record PerfStep(string Name, IReadOnlyList<PerfSample> Samples, string? Error = null)
{
    /// <summary>The first run: code and queries are not warm yet.</summary>
    public PerfSample? Cold => Samples.Count > 0 ? Samples[0] : null;

    /// <summary>The median of the runs after the first, value by value; null with fewer than two runs.</summary>
    public PerfSample? Warm
    {
        get
        {
            if (Samples.Count < 2)
            {
                return null;
            }

            var rest = Samples.Skip(1).ToList();
            return new PerfSample(
                Median(rest.Select(s => s.ReadyMs)),
                Median(rest.Select(s => s.BlockMs)),
                (int)Math.Round(Median(rest.Select(s => (double)s.Sql)), MidpointRounding.AwayFromZero),
                (int)Math.Round(Median(rest.Select(s => (double)s.Contexts)), MidpointRounding.AwayFromZero));
        }
    }

    /// <summary>The middle value; with an even count the mean of the two middle values.</summary>
    public static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        if (sorted.Count == 0)
        {
            throw new ArgumentException("No values.", nameof(values));
        }

        var middle = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2d;
    }
}

/// <summary>The result of one timing run.</summary>
/// <param name="Details">Name and value of what describes the run (version, window, row counts), in order.</param>
/// <param name="StartupMs">From the process start until the first Overview was ready; null when the run ended before.</param>
/// <param name="Steps">The measured steps.</param>
public sealed record PerfReport(IReadOnlyList<KeyValuePair<string, string>> Details, double? StartupMs, IReadOnlyList<PerfStep> Steps)
{
    public bool Failed => StartupMs is null || Steps.Any(s => s.Error is not null);

    /// <summary>The readable report.</summary>
    public string ToMarkdown()
    {
        var text = new StringBuilder("# Timing run\n\n");
        foreach (var (name, value) in Details)
        {
            text.Append("- ").Append(name).Append(": ").Append(value).Append('\n');
        }

        text.Append("- Process start to first Overview: ").Append(StartupMs is { } ms ? Ms(ms) + " ms" : "not reached").Append("\n\n");
        text.Append("| Step | Runs | Cold ready ms | Warm ready ms | Cold block ms | Warm block ms | SQL cold / warm | Contexts cold / warm |\n");
        text.Append("|---|---:|---:|---:|---:|---:|---:|---:|\n");
        foreach (var step in Steps)
        {
            var (cold, warm) = (step.Cold, step.Warm);
            text.Append(CultureInfo.InvariantCulture, $"| {step.Name} | {step.Samples.Count} | {Ms(cold?.ReadyMs)} | {Ms(warm?.ReadyMs)} | {Ms(cold?.BlockMs)} | {Ms(warm?.BlockMs)} | {Count(cold?.Sql)} / {Count(warm?.Sql)} | {Count(cold?.Contexts)} / {Count(warm?.Contexts)} |\n");
        }

        var failed = Steps.Where(s => s.Error is not null).ToList();
        if (failed.Count > 0)
        {
            text.Append("\n## Failed steps\n\n");
            foreach (var step in failed)
            {
                text.Append("- ").Append(step.Name).Append(": ").Append(step.Error).Append('\n');
            }
        }

        return text.ToString();
    }

    private static string Ms(double? value) => value?.ToString("0", CultureInfo.InvariantCulture) ?? "—";

    private static string Count(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "—";
}
