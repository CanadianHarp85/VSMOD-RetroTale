using RetroTale.Core;
using Xunit;

public class ShrineRulesTests
{
    [Theory]
    [InlineData(ShrineGift.None, true, true, ShrineSpear.Stability, 1)]
    [InlineData(ShrineGift.Eternity, false, true, ShrineSpear.Stability, 1)]
    [InlineData(ShrineGift.Eternity, true, false, ShrineSpear.None, 2)]
    [InlineData(ShrineGift.Eternity, true, false, ShrineSpear.Stability, 3)]
    [InlineData(ShrineGift.Eternity, true, false, ShrineSpear.Instability, 2)]
    [InlineData(ShrineGift.Time, false, true, ShrineSpear.Instability, 3)]
    [InlineData(ShrineGift.Time, false, true, ShrineSpear.Stability, 2)]
    [InlineData(ShrineGift.Time, true, false, ShrineSpear.Instability, 1)]
    [InlineData(ShrineGift.Time | ShrineGift.Eternity, true, true, ShrineSpear.Stability, 6)]
    public void MatchesOnlyTheOpposingFaction(ShrineGift gifts, bool rust, bool resolute, ShrineSpear spear, int expected) =>
        Assert.Equal(expected, ShrineRules.Multiplier(gifts, rust, resolute, spear));

    [Fact]
    public void OfferingsRequireTheCorrectGearAndALiveCooldown()
    {
        const long now = 1234;
        var ready = now + ShrineRules.CooldownMs;
        Assert.Equal(1_200_000, ShrineRules.CooldownMs);
        Assert.Equal(ShrineRefusal.CoolingDown, ShrineRules.Check(ShrineGift.None, ShrineGift.Eternity, true, ready, ready - 1));
        Assert.Equal(ShrineRefusal.WrongOffering, ShrineRules.Check(ShrineGift.None, ShrineGift.Eternity, false, ready, ready));
        Assert.Equal(ShrineRefusal.None, ShrineRules.Check(ShrineGift.Time, ShrineGift.Eternity, true, ready, ready));
        Assert.Equal(ShrineRefusal.AlreadyGranted, ShrineRules.Check(ShrineGift.Eternity, ShrineGift.Eternity, true, ready, ready + 1));
    }
}
