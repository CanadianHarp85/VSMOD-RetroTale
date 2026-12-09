using Manifold.Api.Events;
using Manifold.Api.Worldgen;
using RetroTale.Core;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace RetroTale;

internal sealed class VoidPocket(int seed, DestinationDefinition definition) : IWorldgenStrategy
{
    private readonly VoidLayout layout = new(seed, definition.Id);
    private readonly int[,] deposits = new int[2, 3];
    private int mantle;
    private int tanglewood;
    private int[] mycelium = [], mushrooms = [];
    private int[] deck = [];

    public void OnInitialize(IWorldgenInitContext ctx)
    {
        int Block(string code) => ctx.Api.World.GetBlock(new AssetLocation(code))?.Id
            ?? throw new InvalidOperationException($"Missing Void block {code}.");
        mantle = Block("game:mantle");
        tanglewood = Block("retrotale:tanglewood");
        string[] species = ["devilbolete", "blacktrumpet"];
        mycelium = species.Select(name => Block($"retrotale:tanglemycelium-{name}")).ToArray();
        mushrooms = species.Select(name => Block($"game:mushroom-{name}-normal")).ToArray();
        int index = 0;
        foreach (string rock in new[] { "chert", "slate" })
        {
            deposits[index, 0] = Block($"game:rock-{rock}");
            deposits[index, 1] = Block($"game:ore-poor-quartz_nativegold-{rock}");
            deposits[index, 2] = Block($"game:ore-poor-quartz_nativesilver-{rock}");
            index++;
        }
        deck = new[] { "nw", "ne", "sw", "se" }.Select(part => Block(DynamicPlatform.CodeFor(part).ToString())).ToArray();
    }

    public void GenerateColumn(IWorldgenChunkContext ctx)
    {
        var pos = new BlockPos(0, 0, 0, ctx.DimensionId);
        for (int x = ctx.ChunkX * 32; x < (ctx.ChunkX + 1) * 32; x++)
        for (int z = ctx.ChunkZ * 32; z < (ctx.ChunkZ + 1) * 32; z++)
        {
            pos.X = x;
            pos.Z = z;
            int dx = x - Township.X, dz = z - Township.Z;
            int rock = (int)(layout.Hash(dx >> 3, 0, dz >> 3) & 1);
            for (int y = -6; y <= 28; y++)
            {
                int material = layout.Stone(dx, y, dz);
                if (material == 0) continue;
                int ore = y < 0 ? layout.Ore(dx, y, dz, definition.VisitMinutes.HasValue) : 0;
                pos.Y = Township.Floor + y;
                ctx.BlockAccessor.SetBlock(material == 2 ? mantle : deposits[rock, ore], pos);
            }
            if (dx is 0 or 1 && dz is 0 or 1)
            {
                pos.Y = Township.Floor + 1;
                ctx.BlockAccessor.SetBlock(deck[dx + dz * 2], pos);
            }
            if (definition.Id == "void-tangle" && CanGrow(dx, dz))
            {
                if (HasTanglewood(dx, dz))
                {
                    pos.Y = Township.Floor + 1;
                    ctx.BlockAccessor.SetBlock(tanglewood, pos);
                }
                else if (CanGrow(dx - 1, dz) && HasTanglewood(dx - 1, dz))
                {
                    int fungus = (int)(layout.Hash(dx, 1, dz) & 1);
                    pos.Y = Township.Floor;
                    ctx.BlockAccessor.SetBlock(mycelium[fungus], pos);
                    pos.Y++;
                    ctx.BlockAccessor.SetBlock(mushrooms[fungus], pos);
                }
            }
        }
    }

    internal void Furnish(ColumnGeneratedEventArgs column)
    {
        if (definition.Id != "void-tangle") return;
        var acc = column.BlockAccessor;
        var pos = new BlockPos(0, Township.Floor, 0, column.Dimension.InternalId);
        for (int x = column.ChunkX * 32; x < (column.ChunkX + 1) * 32; x++)
        for (int z = column.ChunkZ * 32; z < (column.ChunkZ + 1) * 32; z++)
        {
            pos.X = x;
            pos.Z = z;
            if (mycelium.Contains(acc.GetBlock(pos).Id) && acc.GetBlockEntity(pos) == null)
                acc.SpawnBlockEntity("RetroTaleTangleMycelium", pos);
        }
    }

    private bool CanGrow(int x, int z) => Math.Max(Math.Abs(x), Math.Abs(z)) > 7 &&
        layout.Stone(x, 0, z) != 0 && layout.Stone(x, 1, z) == 0;

    private bool HasTanglewood(int x, int z) =>
        (x & 1) == 0 && layout.Hash(x, 17, z) % 29 == 0;

    internal IEnumerable<(int X, int Z, int Count)> ThiefletPacks() =>
        layout.CreatureSites().Select(site => (site.X, site.Z,
            5 + (int)(layout.Hash(site.X, 39, site.Z) % 16)));

    internal bool IsMonarchium => definition.Id == "void-monarchium";
}
