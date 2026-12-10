using RetroTale.Core;
using Xunit;

public class ReleaseRegressionTests
{
    [Theory]
    [InlineData(long.MaxValue, -1L, long.MaxValue)]
    [InlineData(long.MaxValue, 0L, long.MaxValue)]
    [InlineData(long.MaxValue, 1L, long.MaxValue - 1)]
    [InlineData(long.MinValue, long.MaxValue, 0L)]
    [InlineData(long.MinValue + 1, long.MinValue, 1L)]
    [InlineData(0L, long.MinValue, long.MaxValue)]
    public void RemainingTimeSaturatesWithoutWrapping(long deadline, long now, long expected) =>
        Assert.Equal(expected, VisitCountdown.Remaining(deadline, now));

    [Theory]
    [InlineData(long.MaxValue, "153722867280912:56")]
    [InlineData(long.MinValue, "0:00")]
    [InlineData(59_001L, "1:00")]
    [InlineData(60_000L, "1:00")]
    [InlineData(60_001L, "1:01")]
    public void DisplayRoundsUpWithoutOverflow(long milliseconds, string expected) =>
        Assert.Equal(expected, VisitCountdown.Display(milliseconds));

    [Fact]
    public void UnsortedWarningsReportTheMostUrgentAndMarkAllCrossed()
    {
        int[] schedule = [10, 0, 300, 30, -5, 60];
        Assert.Equal((45, 10), VisitCountdown.Warnings(9_000, 0, schedule));
        Assert.Equal((45, 0), VisitCountdown.Warnings(8_000, 45, schedule));
        Assert.Equal((44, 30), VisitCountdown.Warnings(15_000, 0, schedule));
    }

    [Fact]
    public void WarningBeyondMaskWidthDoesNotAliasTheFirstWarning()
    {
        var schedule = Enumerable.Repeat(10, 33).ToArray();
        schedule[32] = 300;
        Assert.Equal((0, 0), VisitCountdown.Warnings(20_000, 0, schedule));
    }
}
