using RetroTale.Core;
using Xunit;

public class TransplanarTests
{
    [Fact]
    public void TemporalGearsExtendRemainingEntryAndVisitTimeSeparately()
    {
        var link = new LinkState(Guid.NewGuid(), "test", "test", "#123456", 0, 60_000);
        Assert.Equal(60_000L, link.VisitDeadline);
        var first = Assert.IsType<LinkState>(link.AddTemporalGear(10_000, 40));
        Assert.Equal(110_000L, first.ExpiresAtUnixMs);
        Assert.Equal(115_000L, first.VisitDeadline);
        var second = Assert.IsType<LinkState>(first.AddTemporalGear(20_000, 40));
        Assert.Equal(200_000L, second.ExpiresAtUnixMs);
        Assert.Equal(219_500L, second.VisitDeadline);
        Assert.False(second.IsOpen(200_000));
        Assert.Null(second.AddTemporalGear(200_000, 40));
    }

    [Fact]
    public void FourthTemporalGearRequiresBaseTimerOverFortyMinutes()
    {
        var link = new LinkState(Guid.NewGuid(), "test", "test", "#123456", 0, 120_000);
        Assert.Null(link.AddTemporalGear(0, null));
        for (int i = 0; i < 3; i++) link = Assert.IsType<LinkState>(link.AddTemporalGear(0, 40));
        Assert.Null(link.AddTemporalGear(0, 40));
        var permanent = Assert.IsType<LinkState>(link.AddTemporalGear(0, 41));
        Assert.Equal(4, permanent.TemporalGears);
        Assert.Null(permanent.ExpiresAtUnixMs);
        Assert.Equal(long.MaxValue, permanent.VisitDeadline);
        Assert.Null(permanent.AddTemporalGear(0, 41));
    }

    static TransplanarState Ready()
    {
        var s = new TransplanarState();
        foreach (var p in TransplanarState.RepairTargets) s.ContributeRepair(p.Key, p.Value);
        foreach (var k in TransplanarState.MateraCategories) s.ContributeMatera(k, 250);
        Assert.True(s.TryInstallSanzu());
        return s;
    }
    static DestinationDefinition Destination(bool isVoid = false) =>
        new("test", "Test", "#123456", isVoid ? null : 30,
            new() { ["a"] = 1, ["b"] = 2 }, isVoid ? "void" : "overworld");
    static void Insert(TransplanarState s)
    {
        Assert.True(s.TryAddFocus(new("game:b", "b")));
        Assert.True(s.TryAddFocus(new("game:a", "a")));
        Assert.True(s.TryAddFocus(new("game:b", "b")));
    }
    [Fact] public void SetupAcceptsFocusSanzuAndMateraBeforeRepairs()
    {
        var s = new TransplanarState();
        var d = Destination();
        Insert(s);
        Assert.Equal(d, s.MatchRecipe([d]));
        Assert.Null(s.Match([d]));
        Assert.True(s.TryInstallSanzu());
        Assert.False(s.TryInstallSanzu());
        foreach (var k in TransplanarState.MateraCategories.Take(5)) s.ContributeMatera(k, 250);
        Assert.Null(s.Match([d]));
        foreach (var p in TransplanarState.RepairTargets) s.ContributeRepair(p.Key, p.Value);
        Assert.Equal(d, s.Match([d]));
    }
    [Fact] public void AnyFiveFullReservesSufficeAndOthersCanBuffer()
    {
        var s = new TransplanarState();
        foreach (var p in TransplanarState.RepairTargets) s.ContributeRepair(p.Key, p.Value);
        foreach (var k in TransplanarState.MateraCategories.Take(4)) s.ContributeMatera(k, 250);
        Assert.False(s.FullMatera);
        Assert.False(s.Ready);
        Assert.Equal(250, s.ContributeMatera("nature", 300));
        Assert.True(s.TryInstallSanzu());
        Assert.Equal(150, s.ContributeMatera("gravel-sand", 150));
        Assert.Equal(100, s.ContributeMatera("gravel-sand", 150));
        Assert.Equal(0, s.ContributeMatera("gravel-sand", 1));
        Assert.Equal(250, s.Matera["stone"]);
        Assert.Equal(1500, s.MateraTotal);
        Assert.Equal(7, TransplanarState.MateraCategories.Count);
    }
    [Fact] public void SuppliesInAnyOrderWithoutOverconsumption()
    {
        var s = new TransplanarState();
        Assert.Equal(250, s.ContributeMatera("soil", 250));
        Assert.Equal(2, s.ContributeRepair("temporal-gear", 100));
        Assert.Equal(0, s.ContributeRepair("temporal-gear", 1));
        Assert.False(s.Ready);
    }
    [Fact] public void UnorderedExactFocusAndSharedDeadline()
    {
        var s = Ready(); var d = Destination(); Insert(s);
        Assert.Equal(d, s.Match(new[] { d }));
        Assert.Null(s.Match(new[] { d, d with { Id = "ambiguous" } }));
        Assert.True(s.CommitLink(d, Guid.NewGuid(), "retrotale:unique", 1000));
        Assert.Empty(s.Focus);
        Assert.Equal(1801000L, s.Link!.ExpiresAtUnixMs!.Value);
        Assert.True(s.Link.IsOpen(1800999));
        Assert.False(s.Link.IsOpen(1801000));
        Assert.False(s.TryAddFocus(new("game:a", "a")));
    }
    [Fact] public void ExtractionWearOnceRequiresReplenishment()
    {
        var s = Ready();
        foreach (var k in TransplanarState.MateraCategories.Skip(5)) s.Matera.Remove(k);
        var d = Destination(); Insert(s); var id = Guid.NewGuid();
        Assert.True(s.CommitLink(d, id, "retrotale:unique", 0));
        var loss = s.ApplyForcedExtractionWear(id, new Random(42));
        Assert.InRange(loss.Count, 1, 3);
        Assert.DoesNotContain("gravel-sand", loss.Keys);
        Assert.DoesNotContain("nature", loss.Keys);
        Assert.All(loss.Values, n => Assert.InRange(n, 10, 50));
        Assert.Empty(s.ApplyForcedExtractionWear(id, new Random(42)));
        Assert.True(s.CloseLink(id)); Assert.False(s.Ready);
        Assert.True(s.Repaired);
        Assert.False(s.HasSanzu);
        Assert.True(s.TryInstallSanzu());
        Assert.False(s.Ready);
        foreach (var k in TransplanarState.MateraCategories) s.ContributeMatera(k, 250);
        Assert.True(s.Ready);
    }
    [Fact] public void BufferedSanzuSurvivesAtThreshold()
    {
        var s = Ready();
        s.Matera["gravel-sand"] = 50;
        s.Matera.Remove("nature");
        var d = Destination(); Insert(s); var id = Guid.NewGuid();
        Assert.True(s.CommitLink(d, id, "retrotale:buffer", 0));
        var loss = s.ApplyForcedExtractionWear(id, new Random(42), 1, 1, 50, 50);
        Assert.Equal(50, loss.Values.Sum());
        Assert.Equal(1250, s.MateraTotal);
        Assert.True(s.HasSanzu);
        Assert.True(s.CloseLink(id));
        Assert.True(s.Ready);
    }
    [Fact] public void VoidUnlimitedNoHandAndFallException()
    {
        var s = Ready(); var d = Destination(true); Insert(s); var id = Guid.NewGuid();
        Assert.True(s.CommitLink(d, id, "retrotale:void-unique", 0));
        Assert.Null(s.Link!.ExpiresAtUnixMs); Assert.True(s.Link.IsOpen(long.MaxValue));
        Assert.Empty(s.ApplyForcedExtractionWear(id, new Random()));
        Assert.True(s.HasSanzu);
        Assert.True(s.CloseLink(id));
        Assert.True(s.Ready);
        Assert.False(VisitRules.ShowGreatHand("void"));
        Assert.False(VisitRules.KeepInventory("void", true));
        Assert.True(VisitRules.KeepInventory("void", false));
        Assert.True(VisitRules.KeepInventory("dungeon", false));
    }
    [Theory]
    [InlineData("resolute")]
    [InlineData("fungal")]
    public void UntimedNonVoidLinksHaveNoExtractionWear(string kind)
    {
        var s = Ready(); var d = Destination() with { Kind = kind, VisitMinutes = null };
        Insert(s); var id = Guid.NewGuid();
        Assert.True(s.CommitLink(d, id, "retrotale:untimed", 0));
        Assert.Null(s.Link!.ExpiresAtUnixMs);
        Assert.True(s.Link.IsOpen(long.MaxValue));
        Assert.Empty(s.ApplyForcedExtractionWear(id, new Random()));
        Assert.False(VisitRules.ShowExtractionHand(s.Link, kind));
        Assert.True(VisitRules.KeepInventory(kind, false));
        Assert.True(s.HasSanzu);
        Assert.True(s.CloseLink(id));
    }
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonpositiveVisitLimitsRejected(int minutes)
    {
        var s = Ready(); var d = Destination() with { VisitMinutes = minutes };
        Insert(s);
        Assert.False(s.CommitLink(d, Guid.NewGuid(), "retrotale:invalid", 0));
        Assert.Equal(3, s.Focus.Count);
    }
    [Fact] public void SneakMustBeContinuous()
    {
        var t = new SneakTracker(); var id = Guid.NewGuid();
        Assert.False(t.Update(id, "plate", true, 0));
        Assert.False(t.Update(id, "plate", true, 2999));
        Assert.False(t.Update(id, "plate", false, 3000));
        Assert.False(t.Update(id, "plate", true, 4000));
        Assert.True(t.Update(id, "plate", true, 7000));
        Assert.False(t.Update(id, "plate", true, 8000));
    }
    [Fact] public void ReturnPadFiresAt250MsEvenWhenDamageBrieflyLiftsPlayer()
    {
        var tracker = new SneakTracker();
        var id = Guid.NewGuid();
        Assert.False(tracker.UpdateReturnPad(id, "pad", true, true, 0, 0));
        Assert.False(tracker.UpdateReturnPad(id, "pad", true, false, .35, 125));
        Assert.False(tracker.UpdateReturnPad(id, "pad", true, false, .25, 249));
        Assert.True(tracker.UpdateReturnPad(id, "pad", true, false, .2, 250));
        Assert.False(tracker.UpdateReturnPad(id, "pad", true, true, 0, 251));
    }

    [Fact] public void ReturnPadRequiresGroundedStartAndResetsOnReleaseOrLeaving()
    {
        var tracker = new SneakTracker();
        var id = Guid.NewGuid();
        Assert.False(tracker.UpdateReturnPad(id, "pad", true, false, .2, 0));
        Assert.False(tracker.UpdateReturnPad(id, "pad", true, true, 0, 300));
        Assert.False(tracker.UpdateReturnPad(id, "pad", false, true, 0, 549));
        Assert.False(tracker.UpdateReturnPad(id, "pad", true, true, 0, 550));
        Assert.False(tracker.UpdateReturnPad(id, "pad", true, false, .8, 799));
        Assert.False(tracker.UpdateReturnPad(id, "pad", true, true, 0, 800));
        Assert.True(tracker.UpdateReturnPad(id, "pad", true, true, 0, 1050));
    }

    [Fact] public void BagTearsAfterTenMinutesAndEmptyResets()
    {
        var t = new LootbagTimer();
        Assert.Equal(24, LootbagTimer.Slots);
        Assert.Equal(720, LootbagTimer.BloatbagSlots);
        Assert.Equal(8, LootbagTimer.FuzzPerUpgrade);
        Assert.False(t.Advance(true, false, 600000));
        Assert.False(t.Advance(true, true, 599999));
        Assert.True(t.Advance(true, true, 1));
        Assert.False(t.Advance(false, true, 1));
        Assert.Equal(0L, t.ElapsedOverworldMs);
    }
}
