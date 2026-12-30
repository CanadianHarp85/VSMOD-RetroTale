using RetroTale.Core;
using Xunit;

namespace RetroTale.Core.Tests;

public sealed class MycodomLayoutTests
{
    [Fact]
    public void SeedReproducesTerrainAndChangesOtherInstances()
    {
        var original = new MycodomLayout(746);
        var replay = new MycodomLayout(746);
        var other = new MycodomLayout(-9876);
        var cells = from x in Enumerable.Range(-26, 53)
                    from z in Enumerable.Range(-26, 53)
                    select (x, z);

        Assert.Equal(cells.Select(p => Sample(original, p.x, p.z)), cells.Select(p => Sample(replay, p.x, p.z)));
        Assert.Contains(cells, p => Sample(original, p.x, p.z) != Sample(other, p.x, p.z));
        Assert.Contains(cells, p => original.Pool(p.x, p.z));
    }

    [Fact]
    public void GeneratedFungiRespectHeightRangesAndKeepTheDeckClear()
    {
        var layout = new MycodomLayout(56192);
        var cells = from x in Enumerable.Range(-4, 9)
                    from z in Enumerable.Range(-4, 9)
                    select (x, z);
        var forms = cells.Select(p => layout.Feature(p.x, p.z, false)).Where(form => form.Height > 0).ToArray();

        Assert.Equal(4, forms.Select(form => form.Kind).Distinct().Count());
        Assert.All(forms, form =>
        {
            var range = MycodomLayout.MushroomHeights[form.Kind];
            Assert.InRange(form.Height, range.Min, range.Max);
            Assert.False(layout.Arrival(form.X, form.Z));
            Assert.False(layout.Pool(form.X, form.Z));
        });
        Assert.Equal(0, layout.Ground(1, 1));
        Assert.False(layout.Pool(1, 1));
    }

    [Fact]
    public void PoolsFillTheirBasinToEveryBank()
    {
        int wet = 0;
        foreach (int seed in Enumerable.Range(0, 40).Append(1620360828))
        {
            var layout = new MycodomLayout(seed);
            for (int x = -MycodomLayout.Radius; x <= MycodomLayout.Radius; x++)
            for (int z = -MycodomLayout.Radius; z <= MycodomLayout.Radius; z++)
            {
                if (!layout.Pool(x, z)) continue;
                wet++;
                foreach (var (nx, nz) in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) })
                    Assert.True(layout.Pool(nx, nz) || layout.Wall(nx, nz) || layout.Ground(nx, nz) >= 0,
                        $"Seed {seed}: pool at {x},{z} is open at {nx},{nz}");
            }
        }
        Assert.True(wet > 0);
    }

    private static (int Ground, int Ceiling, bool Pool) Sample(MycodomLayout layout, int x, int z) =>
        (layout.Ground(x, z), layout.Ceiling(x, z), layout.Pool(x, z));
}
