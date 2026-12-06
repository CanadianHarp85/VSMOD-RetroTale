using Manifold.Api.Events;
using Manifold.Api.Worldgen;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace RetroTale;

internal sealed class Township : IWorldgenStrategy
{
    internal const int X = 528, Z = 528, Floor = 64;
    private int grass, soil, stone, wood, pad, chest;
    private ItemStack[] loot = [];
    private static readonly (int X, int Z)[] Houses = [(X - 13, Z - 11), (X + 7, Z - 11), (X - 12, Z + 7), (X + 8, Z + 8)];

    public void OnInitialize(IWorldgenInitContext ctx)
    {
        int Block(string code) => ctx.Api.World.GetBlock(new AssetLocation(code))?.Id
            ?? throw new InvalidOperationException($"Missing Township block {code}");
        ItemStack Stack(string code, int count) => new(ctx.Api.World.GetItem(new AssetLocation(code))
            ?? throw new InvalidOperationException($"Missing Township loot {code}"), count);
        grass = Block("game:soil-medium-normal");
        soil = Block("game:soil-medium-none");
        stone = Block("game:cobblestone-granite");
        wood = Block("game:planks-oak-ud");
        pad = Block("retrotale:returnpad");
        chest = Block("game:chest-east");
        loot = [Stack("game:ingot-iron", 2), Stack("game:ingot-copper", 3), Stack("game:bread-spelt-perfect", 2), Stack("game:rope", 2)];
    }

    internal void StockChest(object? sender, ColumnGeneratedEventArgs column)
    {
        const int x = X - 11, z = Z - 9;
        if (column.Dimension.Code.Domain != "retrotale" || column.Dimension.Code.Path != "township" ||
            column.ChunkX != x / 32 || column.ChunkZ != z / 32) return;

        // The worldgen accessor stages changes. The chest exists only after the column commits.
        var pos = new BlockPos(x, Floor + 1, z, column.Dimension.InternalId);
        var acc = column.BlockAccessor;
        if (acc.GetBlockEntity(pos) == null) acc.SpawnBlockEntity("GenericTypedContainer", pos);
        if (acc.GetBlockEntity(pos) is not BlockEntityGenericTypedContainer container)
            throw new InvalidOperationException("Township chest block entity was not created.");
        for (int n = 0; n < loot.Length; n++)
        {
            container.Inventory[n].Itemstack = loot[n].Clone();
            container.Inventory[n].MarkDirty();
        }
        container.MarkDirty();
    }
    public void GenerateColumn(IWorldgenChunkContext ctx)
    {
        var acc = ctx.BlockAccessor;
        var pos = new BlockPos(0, 0, 0, ctx.DimensionId);
        for (int x = ctx.ChunkX * 32; x < (ctx.ChunkX + 1) * 32; x++)
        for (int z = ctx.ChunkZ * 32; z < (ctx.ChunkZ + 1) * 32; z++)
        {
            pos.X = x; pos.Z = z;
            void Set(int y, int id) { pos.Y = y; acc.SetBlock(id, pos); }
            for (int y = Floor - 3; y < Floor; y++) Set(y, soil);
            Set(Floor, x == X && z == Z ? pad : grass);
            for (var i = 0; i < Houses.Length; i++)
            {
                var (hx, hz) = Houses[i];
                int dx = x - hx, dz = z - hz;
                if (dx < 0 || dx > 6 || dz < 0 || dz > 5) continue;
                Set(Floor, wood);
                Set(Floor + 4, wood);
                if (dx == 0 || dx == 6 || dz == 0 || dz == 5)
                    for (int h = 1; h <= 3; h++)
                        if (dx != 3 || dz != 5 || h == 3) Set(Floor + h, h == 1 ? stone : wood);
                if (i == 0 && dx == 2 && dz == 2) Set(Floor + 1, chest);
            }
        }
    }
}
