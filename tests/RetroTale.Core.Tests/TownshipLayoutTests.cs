using RetroTale.Core;
using Xunit;

namespace RetroTale.Core.Tests;

public sealed class TownshipLayoutTests
{
    [Fact]
    public void SameSeedReproducesLayout()
    {
        var first = new TownshipLayout(5087294);
        var second = new TownshipLayout(5087294);

        Assert.Equal(first.Plan, second.Plan);
        Assert.Equal(first.Rock, second.Rock);
        Assert.Equal(first.Wood, second.Wood);
        Assert.Equal(first.Buildings.ToArray(), second.Buildings.ToArray());
    }

    [Fact]
    public void LayoutsVaryAndReserveTheDeckForTravel()
    {
        var layouts = Enumerable.Range(-100, 201).Select(seed => new TownshipLayout(seed)).ToArray();

        Assert.Equal(4, layouts.Select(layout => layout.Plan).Distinct().Count());
        Assert.Equal(4, layouts.Select(layout => layout.Rock).Distinct().Count());
        Assert.Equal(4, layouts.Select(layout => layout.Wood).Distinct().Count());
        Assert.All(layouts, layout =>
        {
            Assert.InRange(layout.Buildings.Count, 4, 9);
            Assert.InRange(layout.Buildings.Count(building => building.Stocked), 2, 5);
            double ruined = (double)layout.Buildings.Count(building => building.Ruined) / layout.Buildings.Count;
            Assert.InRange(ruined, .15, .35);
            Assert.DoesNotContain(layout.Buildings, b => b.X <= 1 && b.X + b.Width > 0 && b.Z <= 1 && b.Z + b.Depth > 0);
        });
    }
}
