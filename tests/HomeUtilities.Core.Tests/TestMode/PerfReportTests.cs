using HomeUtilities.Core.TestMode;
using Xunit;

namespace HomeUtilities.Core.Tests.TestMode;

public class PerfReportTests
{
    private static PerfStep Step(params double[] ready) =>
        new("Bills", [.. ready.Select(ms => new PerfSample(ms, ms / 10, 8, 2))]);

    [Fact]
    public void FirstRunIsColdAndTheMedianOfTheOthersIsWarm()
    {
        var step = Step(900, 210, 190, 250, 200);

        Assert.Equal(900, step.Cold!.ReadyMs);

        // 190, 200, 210, 250 -> (200 + 210) / 2 = 205
        Assert.Equal(205, step.Warm!.ReadyMs);
        Assert.Equal(20.5, step.Warm.BlockMs);
        Assert.Equal(8, step.Warm.Sql);
        Assert.Equal(2, step.Warm.Contexts);
    }

    [Fact]
    public void MedianOfAnOddCountIsTheMiddleValue() => Assert.Equal(3, PerfStep.Median([5, 1, 3]));

    [Fact]
    public void OneRunHasNoWarmValueAndNoRunNoColdValue()
    {
        Assert.Null(Step(900).Warm);
        Assert.Null(Step().Cold);
    }

    [Fact]
    public void MarkdownHasTheTableAndTheFailures()
    {
        var report = new PerfReport(
            [new("App version", "1.0")],
            3853.4,
            [Step(900, 210, 190, 250, 200), new PerfStep("Payments", [], "run 1: boom")]);

        var text = report.ToMarkdown();

        Assert.Contains("- App version: 1.0\n", text, StringComparison.Ordinal);
        Assert.Contains("- Process start to first Overview: 3853 ms\n", text, StringComparison.Ordinal);
        Assert.Contains("| Bills | 5 | 900 | 205 | 90 | 21 | 8 / 8 | 2 / 2 |\n", text, StringComparison.Ordinal);
        Assert.Contains("| Payments | 0 | — | — | — | — | — / — | — / — |\n", text, StringComparison.Ordinal);
        Assert.Contains("- Payments: run 1: boom\n", text, StringComparison.Ordinal);
        Assert.True(report.Failed);
    }

    [Fact]
    public void ARunWithoutOverviewFailed() => Assert.True(new PerfReport([], null, []).Failed);

    [Theory]
    [InlineData(DataModeKind.Test, "5", 5)]
    [InlineData(DataModeKind.Test, "1", 1)]
    [InlineData(DataModeKind.Test, null, null)]
    [InlineData(DataModeKind.Test, "0", null)]
    [InlineData(DataModeKind.Test, "-1", null)]
    [InlineData(DataModeKind.Test, "yes", null)]
    [InlineData(DataModeKind.Test, "51", null)]
    [InlineData(DataModeKind.Normal, "5", null)]
    [InlineData(DataModeKind.Refuse, "5", null)]
    public void OnlyTestModeIsMeasured(DataModeKind mode, string? value, int? expected) =>
        Assert.Equal(expected, PerfRule.Repeat(mode, value));
}
