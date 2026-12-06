using RetroTale.Core;
using Xunit;

public class DynamicPlatformTests
{
    [Fact] public void SharedExtractionWearTriggersOnlyForAnExpiredVisitorOfThatLink()
    {
        var first = Guid.NewGuid();
        var other = Guid.NewGuid();
        var visitor = new ReturnVisit(100, 50, 200, 0, 10_000, LinkId: first);
        Assert.False(visitor.RequiresWear(first, 9999));
        Assert.True(visitor.RequiresWear(first, 10_000));
        Assert.False(visitor.RequiresWear(other, 10_000));
        Assert.False(visitor.Begin(ReturnReason.Pad).RequiresWear(first, 10_000));
        Assert.False(visitor.Begin(ReturnReason.Death).RequiresWear(first, 10_000));
    }

    [Fact] public void DynamicReturnLandingExcludesAllFourPlatformSquares()
    {
        var visit = new ReturnVisit(100, 50, 200, 0, 10_000, LinkId: Guid.NewGuid());
        for (int dx = 0; dx <= 1; dx++)
        for (int dz = 0; dz <= 1; dz++)
            Assert.False(visit.Allows(new ReturnLanding(100 + dx, 51, 200 + dz, 0)));
        Assert.True(visit.Allows(new ReturnLanding(99, 51, 200, 0)));
    }
}
