using RetroTale.Core;
using Xunit;

namespace RetroTale.Core.Tests;

public sealed class VoidLayoutTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(112)]
    [InlineData(-7265)]
    public void EveryTangleSurfaceTileConnectsToArrival(int seed)
    {
        var layout = new VoidLayout(seed, "void-tangle");
        var visited = new HashSet<(int X, int Z)> { (0, 0) };
        var queue = new Queue<(int X, int Z)>(visited);
        while (queue.TryDequeue(out var tile))
        {
            foreach (var (x, z) in new[] { (tile.X - 1, tile.Z), (tile.X + 1, tile.Z),
                (tile.X, tile.Z - 1), (tile.X, tile.Z + 1) })
                if (layout.Stone(x, 0, z) != 0 && visited.Add((x, z))) queue.Enqueue((x, z));
        }
        for (int x = -40; x <= 40; x++)
        for (int z = -40; z <= 40; z++)
            if (layout.Stone(x, 0, z) != 0) Assert.Contains((x, z), visited);
    }

    [Fact]
    public void TimedDepositBonusAddsDepositsWithoutReplacingUntimedDeposits()
    {
        var layout = new VoidLayout(70, "void-tangle");
        int extra = 0;
        for (int x = -96; x < 96; x++)
        for (int z = -96; z < 96; z++)
        {
            int untimed = layout.Ore(x, -2, z, false);
            int timed = layout.Ore(x, -2, z, true);
            if (untimed != 0) Assert.Equal(untimed, timed);
            else if (timed != 0) extra++;
        }
        Assert.True(extra > 0);
    }
}
