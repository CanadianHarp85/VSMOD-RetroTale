using System.Text.Json;
using Manifold.Api.Events;
using Manifold.Api.Worldgen;
using RetroTale.Core;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace RetroTale;

internal sealed class Township : IWorldgenStrategy
{
    public Township() : this(null) { }

    internal Township(int? seed)
    {
        if (seed == null) return;
        this.seed = seed.Value;
        layout = new TownshipLayout(seed.Value);
        endpoint = new();
    }

    internal const int X = 528, Z = 528, Floor = 64;
    private int grass, soil, stone, brick, wood, pad, chest, log, leaves, gravel, hay, barrel, anvil, sign;
    private readonly TownshipLayout? layout;
    private readonly int seed;
    private Dictionary<string, (ItemStack Stack, int Weight, int Max)[]> tables = new(StringComparer.Ordinal);
    private readonly Dictionary<(int X, int Z), int>? endpoint;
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
        stone = Block($"game:cobblestone-{layout?.Rock ?? "granite"}");
        wood = Block($"game:planks-{layout?.Wood ?? "oak"}-ud");
        pad = Block("retrotale:returnpad");
        chest = Block("game:chest-east");
        if (endpoint != null)
        {
            endpoint[(X, Z)] = Block(DynamicPlatform.CodeFor("nw").ToString());
            endpoint[(X + 1, Z)] = Block(DynamicPlatform.CodeFor("ne").ToString());
            endpoint[(X, Z + 1)] = Block(DynamicPlatform.CodeFor("sw").ToString());
            endpoint[(X + 1, Z + 1)] = Block(DynamicPlatform.CodeFor("se").ToString());
            brick = Block($"game:stonebricks-{layout!.Rock}");
            gravel = Block($"game:gravel-{layout.Rock}");
            log = Block($"game:log-grown-{layout.Wood}-ud");
            leaves = Block($"game:leaves-placed-{layout.Wood}");
            hay = Block("game:hay-aged-ud");
            barrel = Block("game:barrel");
            anvil = Block("game:anvil-singlehorn-iron");
            sign = Block("game:signpost");
            var asset = ctx.Api.Assets.Get(new AssetLocation("retrotale", "config/loot/township.json"));
            var raw = JsonSerializer.Deserialize<Dictionary<string, LootEntry[]>>(asset.ToText(),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
            tables = raw.ToDictionary(pair => pair.Key,
                pair => pair.Value.Select(entry => (entry.Block
                    ? new ItemStack(ctx.Api.World.GetBlock(new AssetLocation(entry.Code))
                        ?? throw new InvalidOperationException($"Missing Township loot {entry.Code}"))
                    : Stack(entry.Code, 1), entry.Weight, entry.Max)).ToArray(),
                StringComparer.Ordinal);
        }
        loot = [Stack("game:ingot-iron", 2), Stack("game:ingot-copper", 3), Stack("game:bread-spelt-perfect", 2), Stack("game:rope", 2)];
    }

    internal void StockChest(ColumnGeneratedEventArgs column)
    {
        if (column.Dimension.Code.Domain != "retrotale") return;
        if (layout == null)
        {
            StockChest(column, Houses[0].X + 2, Houses[0].Z + 2, loot);
            return;
        }
        foreach (var building in layout.Buildings.Where(building => building.Stocked))
        {
            int x = X + building.X + 1, z = Z + building.Z + 1;
            if (column.ChunkX != x / 32 || column.ChunkZ != z / 32) continue;
            var random = new Random(CoordinateSeed(x, z));
            var entries = tables[building.Role];
            int total = entries.Sum(entry => entry.Weight);
            var supplies = new ItemStack[random.Next(3, 6)];
            for (int i = 0; i < supplies.Length; i++)
            {
                int roll = random.Next(total);
                var selected = entries.First(entry => (roll -= entry.Weight) < 0);
                supplies[i] = selected.Stack.Clone();
                supplies[i].StackSize = random.Next(1, selected.Max + 1);
            }
            StockChest(column, x, z, supplies);
        }
    }

    private static void StockChest(ColumnGeneratedEventArgs column, int x, int z, ItemStack[] supplies)
    {
        if (column.ChunkX != x / 32 || column.ChunkZ != z / 32) return;
        // The worldgen accessor stages changes. The chest exists only after the column commits.
        var pos = new BlockPos(x, Floor + 1, z, column.Dimension.InternalId);
        var acc = column.BlockAccessor;
        if (acc.GetBlockEntity(pos) == null) acc.SpawnBlockEntity("GenericTypedContainer", pos);
        if (acc.GetBlockEntity(pos) is not BlockEntityGenericTypedContainer container)
            throw new InvalidOperationException("Township chest block entity was not created.");
        for (int n = 0; n < supplies.Length; n++)
        {
            container.Inventory[n].Itemstack = supplies[n].Clone();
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
            if (layout != null)
            {
                GenerateTownCell(x, z, Set);
                continue;
            }
            for (int y = Floor - 3; y < Floor; y++) Set(y, soil);
            Set(Floor, endpoint == null && x == X && z == Z ? pad : grass);
            if (endpoint != null && endpoint.TryGetValue((x, z), out int part)) Set(Floor + 1, part);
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

    private int CoordinateSeed(int x, int z) => unchecked(seed * 486187739 + x * 73856093 ^ z * 19349663);

    private void GenerateTownCell(int worldX, int worldZ, Action<int, int> set)
    {
        int x = worldX - X, z = worldZ - Z;
        var building = layout!.Buildings.FirstOrDefault(b => x >= b.X && x < b.X + b.Width &&
            z >= b.Z && z < b.Z + b.Depth);
        bool path = layout.IsPath(x, z);
        int distance = Math.Max(Math.Abs(x), Math.Abs(z));
        int ground = distance < 27 || path || building != null ? Floor :
            Floor + (int)Math.Round(1.5 * Math.Sin((x + (seed & 31)) * .17) * Math.Cos(z * .13));
        for (int y = ground - 4; y < ground; y++) set(y, soil);
        set(ground, path ? stone : grass);
        if (endpoint!.TryGetValue((worldX, worldZ), out int part))
        {
            set(Floor + 1, part);
            return;
        }
        if (building == null)
        {
            if (x is >= -7 and <= -5 && z is >= -1 and <= 1 && (x != -6 || z != 0)) set(Floor + 1, stone);
            if (x == 4 && z == 3) set(Floor + 1, sign);
            if (x is >= -7 and <= -4 && z is >= 5 and <= 8) set(Floor, soil);
            if (distance >= 28 && !path && (CoordinateSeed(worldX, worldZ) & 127) == 0)
            {
                for (int y = 1; y <= 4; y++) set(ground + y, log);
                set(ground + 5, leaves);
                set(ground + 6, leaves);
            }
            else if (distance >= 25 && !path && (CoordinateSeed(worldX, worldZ) & 31) == 7)
                set(ground + 1, leaves);
            return;
        }

        int dx = x - building.X, dz = z - building.Z;
        int height = building.Storeys * 4 + (building.Role == "chapel" ? 1 : 0);
        bool edge = dx == 0 || dz == 0 || dx == building.Width - 1 || dz == building.Depth - 1;
        bool door = (Math.Abs(building.X + building.Width / 2) > Math.Abs(building.Z + building.Depth / 2))
            ? dx == (building.X < 0 ? building.Width - 1 : 0) && dz == building.Depth / 2
            : dz == (building.Z < 0 ? building.Depth - 1 : 0) && dx == building.Width / 2;
        bool collapsed = building.Ruined && ((CoordinateSeed(worldX, worldZ) >> 5) & 3) < 2;
        set(Floor, wood);
        if (edge)
        {
            for (int y = 1; y <= height; y++)
            {
                if ((door && y <= 2) || (y % 4 == 3 && (dx + dz) % 3 == 1) ||
                    (collapsed && y > 2)) continue;
                set(Floor + y, y == 1 ? stone :
                    dx is 0 || dx == building.Width - 1 ? brick : wood);
            }
        }
        if (!collapsed)
        {
            if (building.Storeys == 2 && !edge && (dx > 2 || dz > 2)) set(Floor + 4, wood);
            int pitch = building.Gable ? Math.Min(dx, building.Width - 1 - dx) : 0;
            set(Floor + height + 1 + pitch, wood);
        }
        else if (!edge && (dx + dz) % 4 == 0) set(Floor + 1, gravel);

        if (dx == 1 && dz == 1 && building.Stocked) set(Floor + 1, chest);
        if (dx == 2 && dz == 1)
        {
            int prop = building.Role switch { "smithy" => anvil, "granary" => hay, "storehouse" => barrel, _ => 0 };
            if (prop != 0) set(Floor + 1, prop);
        }
    }

    private sealed record LootEntry(string Code, int Weight, int Max, bool Block);
}
