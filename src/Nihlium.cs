using Manifold.Api.Worldgen;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace RetroTale;

internal sealed class Nihlium : IWorldgenStrategy
{
    private readonly int seed, minX, maxX, minZ, maxZ, meteorX, meteorZ;
    private readonly (int X, int Z, int Radius)[] craters;
    private IWorldAccessor world = null!;
    private EntityProperties kuleyda = null!;
    private int basalt, gravel, meteorite;
    private int[] deck = [];

    internal Nihlium(int seed)
    {
        this.seed = seed;
        var random = new Random(seed);
        int width = random.Next(2, 6), length = random.Next(3, 8);
        minX = -(width / 2) * 32 - 16;
        minZ = -(length / 2) * 32 - 16;
        maxX = minX + width * 32 - 1;
        maxZ = minZ + length * 32 - 1;
        meteorX = width % 2 == 0 ? -26 : 24;
        meteorZ = 18 + random.Next(-4, 5);
        craters =
        [
            (meteorX, meteorZ, 17),
            (-18, -24, random.Next(8, 14)),
            (12, -26, random.Next(7, 12)),
            (width % 2 == 0 ? 2 : -23, 23, 10)
        ];
    }

    public void OnInitialize(IWorldgenInitContext context)
    {
        world = context.Api.World;
        int Resolve(string code) => world.GetBlock(new AssetLocation(code))?.Id ??
            throw new InvalidOperationException($"Missing Nihlium block {code}.");
        basalt = Resolve("game:rock-basalt");
        gravel = Resolve("game:gravel-basalt");
        meteorite = Resolve("game:meteorite-iron");
        deck = new[] { "nw", "ne", "sw", "se" }.Select(p => Resolve(DynamicPlatform.CodeFor(p).ToString())).ToArray();
        kuleyda = world.GetEntityType(new AssetLocation("retrotale:kuleyda-nihlium")) ??
            throw new InvalidOperationException("Missing Nihlium Kuleyda.");
    }

    private bool Inside(int x, int z)
    {
        int insetX = (int)(4 + 4 * Math.Sin(z * .12) + 3 * Math.Sin(z * .051));
        int insetZ = (int)(4 + 4 * Math.Cos(x * .14) + 3 * Math.Cos(x * .061));
        return x >= minX + Math.Max(0, insetX) && x <= maxX - Math.Max(0, insetX) &&
            z >= minZ + Math.Max(0, insetZ) && z <= maxZ - Math.Max(0, insetZ);
    }

    private uint Hash(int x, int z) => unchecked(((uint)(x * 374761393 + z * 668265263 + seed) ^ 0x517cc1b7u) * 1274126177u);

    private int Surface(int x, int z)
    {
        int radius = Math.Max(Math.Min(Math.Abs(x), Math.Abs(x - 1)), Math.Min(Math.Abs(z), Math.Abs(z - 1)));
        if (radius < 5) return 0;
        int y = (int)Math.Round(2 * Math.Sin((x + seed % 80) * .11) + Math.Cos(z * .18));
        foreach (var crater in craters)
        {
            double dx = (x - crater.X) / (double)crater.Radius;
            double dz = (z - crater.Z) / (double)crater.Radius;
            double distance = Math.Sqrt(dx * dx + dz * dz);
            if (distance < .81) y -= (int)Math.Ceiling(5 * (1 - distance / .81));
            else if (distance <= 1) y++;
        }
        return y;
    }

    private double MeteorRadiusSquared(int x, int z, int y)
    {
        double dx = (x - meteorX - y * .34) / 8.5;
        double dz = (z - meteorZ + y * .16) / 6.5;
        double dy = (y + 3) / 7.5;
        return dx * dx + dz * dz + dy * dy;
    }

    public void GenerateColumn(IWorldgenChunkContext context)
    {
        var pos = new BlockPos(0, 0, 0, context.DimensionId);
        for (int lx = 0; lx < 32; lx++)
        for (int lz = 0; lz < 32; lz++)
        {
            pos.X = context.ChunkX * 32 + lx;
            pos.Z = context.ChunkZ * 32 + lz;
            int x = pos.X - Township.X, z = pos.Z - Township.Z;
            if (!Inside(x, z)) continue;
            int surface = Surface(x, z);
            for (int y = -15; y <= Math.Max(surface, 5); y++)
            {
                int block = MeteorRadiusSquared(x, z, y) < .96 + Hash(x + y, z) % 13 / 100d ? meteorite
                    : y < surface ? basalt
                    : y == surface ? gravel : 0;
                if (block == 0) continue;
                pos.Y = Township.Floor + y;
                context.BlockAccessor.SetBlock(block, pos);
            }
            if (x is 0 or 1 && z is 0 or 1)
            {
                pos.Y = Township.Floor + 1;
                context.BlockAccessor.SetBlock(deck[x + z * 2], pos);
            }
        }
    }

    internal void SpawnEncounters(int dimension)
    {
        var random = new Random(seed ^ 1709);
        var sites = new List<(int X, int Z)>();
        int target = Math.Clamp((maxX - minX + 1) * (maxZ - minZ + 1) / 400, 14, 44);
        for (int i = 0; i < 400 && sites.Count < target; i++)
        {
            int x = random.Next(minX + 8, maxX - 7), z = random.Next(minZ + 8, maxZ - 7);
            if (!Inside(x, z) || x * x + z * z < 13 * 13 ||
                MeteorRadiusSquared(x, z, -3) < 2 ||
                sites.Any(site => (site.X - x) * (site.X - x) + (site.Z - z) * (site.Z - z) < 64)) continue;
            int y = Township.Floor + Surface(x, z) + 1;
            var entity = world.ClassRegistry.CreateEntity(kuleyda);
            entity.Pos.SetPos(Township.X + x + .5, y + .02, Township.Z + z + .5);
            entity.Pos.Dimension = dimension;
            world.SpawnEntity(entity);
            sites.Add((x, z));
        }
    }
}
