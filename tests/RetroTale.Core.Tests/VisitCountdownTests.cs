using RetroTale.Core;
using Xunit;

public class VisitCountdownTests
{
    [Fact] public void ReentryNeverResetsSharedDeadline()
    {
        long opened = 1000;
        long deadline = VisitCountdown.LinkDeadline(0, opened);
        Assert.Equal(661_000L, deadline);
        Assert.Equal(deadline, VisitCountdown.LinkDeadline(deadline, opened + 60_000));
        Assert.Equal("10:00", VisitCountdown.Display(VisitCountdown.Remaining(deadline, opened + 60_000)));
        Assert.Equal(0L, VisitCountdown.Remaining(deadline, deadline + 1));
        Assert.Equal(deadline, VisitCountdown.LinkDeadline(deadline, deadline + 1));
    }

    [Fact] public void WarningsFireOnceAtEachThresholdAndStopAtExpiry()
    {
        int mask = 0;
        foreach (int threshold in new[] { 300, 60, 30, 10 })
        {
            Assert.Equal(0, VisitCountdown.Warnings(threshold * 1000L + 1, mask).Notice);
            var warning = VisitCountdown.Warnings(threshold * 1000L, mask);
            Assert.Equal(threshold, warning.Notice);
            mask = warning.Mask;
            Assert.Equal(0, VisitCountdown.Warnings(threshold * 1000L - 1, mask).Notice);
        }
        Assert.Equal((15, 0), VisitCountdown.Warnings(0, mask));
    }

    [Fact] public void LateJoinOnlyEmitsMostUrgentCrossedWarning()
    {
        Assert.Equal((7, 30), VisitCountdown.Warnings(12_000, 0));
        Assert.Equal((15, 10), VisitCountdown.Warnings(10_000, 7));
        Assert.Equal("0:01", VisitCountdown.Display(1));
        Assert.Equal("0:00", VisitCountdown.Display(0));
    }
}
