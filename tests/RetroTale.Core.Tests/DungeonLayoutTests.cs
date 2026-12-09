using RetroTale.Core;
using Xunit;

namespace RetroTale.Core.Tests;

public sealed class DungeonLayoutTests
{
    [Theory]
    [InlineData("buried-labyrinth", 710)]
    [InlineData("shattered-depths", -103)]
    [InlineData("jonas-workshop", 83)]
    public void EachRoomHasAnUntrappedRouteBackToTheTransplanar(string destination, int seed)
    {
        var layout = new DungeonLayout(seed, destination);
        var visited = new HashSet<(int X, int Z)> { (0, 0) };
        var pending = new Queue<(int X, int Z)>(visited);
        while (pending.TryDequeue(out var pos))
        {
            foreach (var (x, z) in new[] { (pos.X - 1, pos.Z), (pos.X + 1, pos.Z),
                (pos.X, pos.Z - 1), (pos.X, pos.Z + 1) })
                if (layout.Open(x, z) && !layout.Trap(x, z) && visited.Add((x, z)))
                    pending.Enqueue((x, z));
        }
        Assert.All(layout.Rooms, room => Assert.Contains((room.X, room.Z), visited));
    }
}
