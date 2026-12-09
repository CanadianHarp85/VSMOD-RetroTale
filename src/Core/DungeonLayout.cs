using System;
using System.Collections.Generic;
using System.Linq;

namespace RetroTale.Core;

internal sealed class DungeonLayout
{
    private const int Spacing = 12;
    private readonly List<Room> rooms = [];
    private readonly List<(Room A, Room B)> passages = [];
    private readonly HashSet<(int X, int Z)> traps = [];
    internal IReadOnlyList<Room> Rooms => rooms;

    internal DungeonLayout(int seed, string destination)
    {
        if (destination == "jonas-workshop")
        {
            BuildWorkshop();
            return;
        }
        var random = new Random(seed);
        var map = new Dictionary<(int X, int Z), Room>();
        for (int x = -2; x <= 2; x++)
        for (int z = -2; z <= 2; z++)
            map[(x, z)] = new Room(x * Spacing, z * Spacing, random.Next(3, 6), random.Next(3, 6));
        var origin = new Room(0, 0, 5, 5);
        map[(0, 0)] = origin;
        rooms.Add(origin);
        var visited = new HashSet<(int X, int Z)> { (0, 0) };
        var path = new Stack<(int X, int Z)>();
        path.Push((0, 0));
        while (path.TryPeek(out var current))
        {
            var choices = new[] { (current.X - 1, current.Z), (current.X + 1, current.Z),
                (current.X, current.Z - 1), (current.X, current.Z + 1) }
                .Where(p => map.ContainsKey(p) && !visited.Contains(p)).ToArray();
            if (choices.Length == 0) { path.Pop(); continue; }
            var next = choices[random.Next(choices.Length)];
            var room = map[next];
            passages.Add((map[current], room));
            if (destination == "shattered-depths" && current != (0, 0) && random.Next(4) != 0)
                AddTrapPatch(map[current], room, random);
            rooms.Add(room);
            visited.Add(next);
            path.Push(next);
        }
    }

    private void BuildWorkshop()
    {
        Room Add(int x, int z, int width, int depth)
        {
            var room = new Room(x, z, width, depth);
            rooms.Add(room);
            return room;
        }
        var entry = Add(0, 0, 6, 6);
        var forge = Add(0, -17, 7, 6);
        var assembly = Add(0, 17, 7, 6);
        var west = Add(-18, 0, 7, 6);
        var east = Add(18, 0, 7, 6);
        var northWest = Add(-18, -17, 7, 6);
        var northEast = Add(18, -17, 7, 6);
        var southWest = Add(-18, 17, 7, 6);
        var southEast = Add(18, 17, 7, 6);
        passages.AddRange([(entry, forge), (entry, assembly), (entry, west), (entry, east),
            (forge, northWest), (forge, northEast), (assembly, southWest), (assembly, southEast),
            (west, northWest), (east, southEast)]);
    }

    private void AddTrapPatch(Room from, Room to, Random random)
    {
        int x = (from.X + to.X) / 2, z = (from.Z + to.Z) / 2;
        int side = random.Next(2) == 0 ? -1 : 1;
        for (int i = -1; i <= 1; i++)
        {
            if (from.X == to.X) traps.Add((x + side, z + i));
            else traps.Add((x + i, z + side));
        }
    }

    internal bool Open(int x, int z) => rooms.Any(room => room.Contains(x, z)) ||
        passages.Any(pair =>
            x >= Math.Min(pair.A.X, pair.B.X) - 2 && x <= Math.Max(pair.A.X, pair.B.X) + 2 &&
            z >= Math.Min(pair.A.Z, pair.B.Z) - 2 && z <= Math.Max(pair.A.Z, pair.B.Z) + 2);

    internal bool Trap(int x, int z) => traps.Contains((x, z));

    internal sealed record Room(int X, int Z, int HalfWidth, int HalfDepth)
    {
        internal bool Contains(int x, int z) => Math.Abs(x - X) <= HalfWidth && Math.Abs(z - Z) <= HalfDepth;
    }
}
