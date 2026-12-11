using Manifold.Api.Worldgen;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace RetroTale;

internal sealed class HauntedDisc(int seed) : IWorldgenStrategy
{
    private const int Radius = 132;
    private static readonly AssetLocation PineCode = new("game", "reachingpine");
    private static readonly AssetLocation DuskwoodCode = new("game", "weepingduskwood");
    private int soil, stone;
    private int[] deck = [];
    private IServerWorldAccessor world = null!;

    public void OnInitialize(IWorldgenInitContext context)
    {
        world = (IServerWorldAccessor)context.Api.World;
        int Block(AssetLocation code) => world.GetBlock(code)?.Id
            ?? throw new InvalidOperationException($"Missing Haunted Disc block {code}.");
        soil = Block(new AssetLocation("game:soil-low-none"));
        stone = Block(new AssetLocation("game:rock-basalt"));
        deck = new[] { "nw", "ne", "sw", "se" }.Select(part => Block(DynamicPlatform.CodeFor(part))).ToArray();
    }

    public void GenerateColumn(IWorldgenChunkContext context)
    {
        int minX = context.ChunkX * 32, minZ = context.ChunkZ * 32;
        var pos = new BlockPos(0, 0, 0, context.DimensionId);
        for (int x = minX; x < minX + 32; x++)
        for (int z = minZ; z < minZ + 32; z++)
        {
            int dx = x - Township.X, dz = z - Township.Z;
            if ((long)dx * dx + (long)dz * dz > Radius * Radius) continue;

            pos.X = x;
            pos.Z = z;
            int top = Surface(dx, dz);
            for (int y = Township.Floor - 6; y < top; y++)
            {
                pos.Y = y;
                context.BlockAccessor.SetBlock(stone, pos);
            }
            pos.Y = top;
            context.BlockAccessor.SetBlock(soil, pos);

            if (dx is 0 or 1 && dz is 0 or 1)
            {
                pos.Y = Township.Floor + 1;
                context.BlockAccessor.SetBlock(deck[dx + dz * 2], pos);
            }
        }

        // Leave six blocks around each tree for the widest crown and keep all writes in this column.
        for (int x = minX + 8; x <= minX + 24; x += 16)
        for (int z = minZ + 8; z <= minZ + 24; z += 16)
        {
            int dx = x - Township.X, dz = z - Township.Z;
            long distanceSquared = (long)dx * dx + (long)dz * dz;
            if (distanceSquared < 14 * 14 || distanceSquared > (Radius - 7) * (Radius - 7)) continue;

            var random = new LCGRandom(seed);
            random.InitPositionSeed(x, z);
            var code = random.NextInt(2) == 0 ? PineCode : DuskwoodCode;
            if (!world.TreeGenerators.TryGetValue(code, out var tree))
                throw new InvalidOperationException($"Missing Haunted Disc tree generator {code}.");
            pos.Set(x, Surface(dx, dz) + 1, z);
            tree.GrowTree(context.BlockAccessor, pos, new TreeGenParams { size = 1 }, random);
        }
    }

    private int Surface(int dx, int dz) => Township.Floor + (dx * dx + dz * dz < 14 * 14
        ? 0
        : (int)Math.Round(1.45 * Math.Sin(dx / 15.0 + seed % 97) * Math.Cos(dz / 13.0)));
}
