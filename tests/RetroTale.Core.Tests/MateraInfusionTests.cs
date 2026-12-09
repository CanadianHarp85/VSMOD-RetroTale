using RetroTale.Core;
using Xunit;

public sealed class MateraInfusionTests
{
    [Fact]
    public void FiveReservationsCapEachCategoryAndProtectExcess()
    {
        var state = new MateraInfusion();
        for (int i = 0; i < 5; i++) Assert.Equal(1, state.Contribute(i, 1));
        Assert.False(state.CanFill(5));
        Assert.False(state.CanFill(6));
        Assert.Equal(0, state.Contribute(-1, 500));
        Assert.Equal(0, state.Contribute(0, -100));
        for (int i = 0; i < 5; i++) Assert.Equal(499, state.Contribute(i, 510));
        Assert.Equal(2500, state.Reserves.Sum());
        Assert.Equal(5, state.Completed);
        Assert.True(state.Finished);
        Assert.Equal(0, state.Contribute(0, 500));
    }

    [Fact]
    public void SavedPartialWaterCanFinishTheFifthReserve()
    {
        var reloaded = MateraInfusion.Restore([500, 500, 497, 500, 500, 0, 0]);
        Assert.Equal(4, reloaded.Completed);
        Assert.Equal(3, reloaded.Available(2));
        Assert.Equal(3, reloaded.Contribute(2, 10));
        Assert.True(reloaded.Finished);
        Assert.False(reloaded.CanFill(2));
    }

    [Fact]
    public void ReusableRechargeBeforeRepairsKeepsSanzuAndOpenLinkRequirements()
    {
        var dt = new TransplanarState();
        Assert.True(dt.ReplenishMatera());
        Assert.False(dt.Ready);
        foreach (var repair in TransplanarState.RepairTargets) dt.ContributeRepair(repair.Key, repair.Value);
        Assert.True(dt.ReplenishMatera());
        Assert.Equal(1750, dt.MateraTotal);
        Assert.Equal(7, dt.NonemptyMateraCategories);
        Assert.False(dt.HasSanzu);
        Assert.False(dt.Ready);
        Assert.True(dt.TryInstallSanzu());
        dt.Link = new(Guid.NewGuid(), "township", "retrotale:township", "#669c57", 0, 660_000);
        Assert.False(dt.ReplenishMatera());
    }
}
