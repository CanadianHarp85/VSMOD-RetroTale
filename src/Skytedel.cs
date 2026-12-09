using Manifold.Api.Events;
using Manifold.Api.Worldgen;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace RetroTale;

internal sealed class Skytedel(int seed) : IWorldgenStrategy
{
    private const int CenterZ = -18;
    private const int Radius = 37;
    private static readonly (int X, int Z)[] Gardens = [(-20, -11), (20, -8), (-13, -36), (13, -38)];
    private static readonly (string Code, int X, int Z)[] Encounters =
    [
        ("retrotale:seraph-survivor", -12, -2),
        ("retrotale:witness", 16, -17), ("retrotale:witness", -12, -25),
        ("retrotale:thieflet", 11, -3), ("retrotale:thieflet", 10, -5),
        ("retrotale:thieflet", -23, -22), ("retrotale:thieflet", -24, -22),
        ("game:drifter-deep", -19, -34), ("game:drifter-normal", 18, -28),
        ("game:bowtorn-deep", 17, -24), ("game:shiver-deep", 0, -18)
    ];
    private readonly Dictionary<string, EntityProperties> creatures = new(StringComparer.Ordinal);
    private readonly List<(int X, int Z, int Height)> houses = [];
    private IWorldAccessor world = null!;
    private int rock, paving, wall, wood, soil, farmland, crop, mature, water, trunk, leaf;
    private int[] deck = [];

    private static double Distance(int x, int z) => Math.Sqrt(x * x + (z - CenterZ) * (z - CenterZ));

    private static int Terrace(int x, int z)
    {
        if (Math.Abs(x) <= 2 || Math.Abs(z - CenterZ) <= 2)
            return Math.Clamp((int)Math.Round((18 - Math.Max(Math.Abs(x), Math.Abs(z - CenterZ))) * .58), 0, 10);
        double distance = Distance(x, z);
        return distance < 9 ? 10 : distance < 15 ? 6 : distance < 21 ? 3 : 0;
    }

    public void OnInitialize(IWorldgenInitContext ctx)
    {
        world = ctx.Api.World;
        int Block(string code) => world.GetBlock(new AssetLocation(code))?.Id ??
            throw new InvalidOperationException($"Missing Skytedel block {code}.");
        rock = Block("game:rock-limestone");
        paving = Block("game:cobblestone-limestone");
        wall = Block("game:stonebricks-limestone");
        wood = Block("game:planks-oak-ud");
        soil = Block("game:soil-medium-normal");
        farmland = Block("game:farmland-moist-medium");
        crop = Block("game:crop-carrot-4");
        mature = Block("game:crop-carrot-7");
        water = Block("game:water-still-7");
        trunk = Block("game:log-grown-oak-ud");
        leaf = Block("retrotale:skytedel-applefoliage");
        deck = new[] { "nw", "ne", "sw", "se" }.Select(part => Block(DynamicPlatform.CodeFor(part).ToString())).ToArray();
        var random = new Random(seed);
        foreach (var (x, z) in new[] { (-11, 3), (10, 3), (-20, -23), (23, -20), (8, -32), (-8, -31) })
            houses.Add((x + random.Next(-1, 2), z + random.Next(-1, 2), random.Next(3, 6)));
        foreach (string code in Encounters.Select(entry => entry.Code).Distinct())
            creatures[code] = world.GetEntityType(new AssetLocation(code)) ??
                throw new InvalidOperationException($"Missing Skytedel creature {code}.");
    }

    private static bool Garden(int x, int z) => Gardens.Any(g => Math.Abs(x - g.X) <= 3 && Math.Abs(z - g.Z) <= 3);

    public void GenerateColumn(IWorldgenChunkContext ctx)
    {
        var pos = new BlockPos(0, 0, 0, ctx.DimensionId);
        for (int x = ctx.ChunkX * 32; x < (ctx.ChunkX + 1) * 32; x++)
        for (int z = ctx.ChunkZ * 32; z < (ctx.ChunkZ + 1) * 32; z++)
        {
            int dx = x - Township.X, dz = z - Township.Z;
            double distance = Distance(dx, dz);
            if (distance > Radius) continue;
            int y = Terrace(dx, dz);
            pos.X = x;
            pos.Z = z;
            void Set(int height, int id)
            {
                pos.Y = Township.Floor + height;
                ctx.BlockAccessor.SetBlock(id, pos);
            }

            int underside = -3 - (int)((Radius - distance) / 3);
            for (int height = underside; height < y; height++) Set(height, rock);
            Set(y, paving);
            if (distance > Radius - 1.4 && (dx + dz) % 2 == 0) Set(y + 1, wall);

            if (Garden(dx, dz))
            {
                var center = Gardens.First(g => Math.Abs(dx - g.X) <= 3 && Math.Abs(dz - g.Z) <= 3);
                if (dx == center.X && dz == center.Z) Set(y, water);
                else if ((dx & 1) == 0)
                {
                    Set(y, farmland);
                    Set(y + 1, (dz & 1) == 0 ? mature : crop);
                }
                else Set(y, soil);
            }

            foreach (var (cx, cz) in Gardens)
            {
                int treeX = cx + Math.Sign(cx) * 5;
                if (Math.Abs(dx - treeX) > 2 || Math.Abs(dz - cz) > 2) continue;
                int trunkBase = Terrace(treeX, cz);
                if (dx == treeX && dz == cz)
                {
                    Set(trunkBase, soil);
                    for (int height = 1; height <= 4; height++) Set(trunkBase + height, trunk);
                }
                if (Math.Abs(dx - treeX) + Math.Abs(dz - cz) <= 3 && (dx != treeX || dz != cz))
                    Set(trunkBase + 4, leaf);
                if (Math.Abs(dx - treeX) <= 1 && Math.Abs(dz - cz) <= 1)
                    Set(trunkBase + 5, leaf);
            }

            foreach (var (hx, hz, height) in houses)
                if (Math.Abs(dx - hx) <= 3 && Math.Abs(dz - hz) <= 3)
                    Building(dx - hx, dz - hz, 3, Terrace(hx, hz), height, wood, Set);
            if (Math.Abs(dx) <= 6 && Math.Abs(dz - CenterZ) <= 6)
                Building(dx, dz - CenterZ, 6, 10, 8, wall, Set);

            if (dx is 0 or 1 && dz is 0 or 1) Set(1, deck[dx + dz * 2]);
        }
    }

    private void Building(int x, int z, int radius, int floor, int height, int roof, Action<int, int> set)
    {
        set(floor, wall);
        for (int row = 1; row < height; row++)
        {
            bool door = z == radius && Math.Abs(x) <= 1 && row <= 3;
            bool opening = row == 3 && (Math.Abs(x) == radius && z % 3 == 0 || Math.Abs(z) == radius && x % 3 == 0);
            if (!door && !opening && (Math.Abs(x) == radius || Math.Abs(z) == radius)) set(floor + row, wall);
        }
        set(floor + height, roof);
        if (roof == wall && (Math.Abs(x) == radius || Math.Abs(z) == radius) && (x + z) % 2 == 0)
            set(floor + height + 1, wall);
    }

    internal void InitializeGardens(ColumnGeneratedEventArgs column)
    {
        var acc = column.BlockAccessor;
        foreach (var (cx, cz) in Gardens)
        for (int x = cx - 3; x <= cx + 3; x++)
        for (int z = cz - 3; z <= cz + 3; z++)
        {
            var pos = new BlockPos(Township.X + x, Township.Floor + Terrace(x, z), Township.Z + z,
                column.Dimension.InternalId);
            if (pos.X >> 5 != column.ChunkX || pos.Z >> 5 != column.ChunkZ || acc.GetBlock(pos).Id != farmland) continue;
            if (acc.GetBlockEntity(pos) == null) acc.SpawnBlockEntity("Farmland", pos);
        }
    }

    internal void SpawnEncounters(int dimension)
    {
        foreach (var (code, x, z) in Encounters)
        {
            var pos = new BlockPos(Township.X + x, Township.Floor + Terrace(x, z) + 1, Township.Z + z, dimension);
            var acc = world.BlockAccessor;
            while (pos.Y < Township.Floor + 21 && acc.GetBlock(pos).CollisionBoxes is { Length: > 0 }) pos.Y++;
            var entity = world.ClassRegistry.CreateEntity(creatures[code]);
            entity.Pos.SetPos(pos.X + .5, pos.Y + (code == "retrotale:witness" ? 1.5 : .02), pos.Z + .5);
            entity.Pos.Dimension = dimension;
            world.SpawnEntity(entity);
        }
    }
}
