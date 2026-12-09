using System.Text.Json;
using Manifold.Api.Events;
using Manifold.Api.Worldgen;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace RetroTale;

internal sealed class DesertedValley(int seed) : IWorldgenStrategy
{
    private const int Floor = Township.Floor;
    private readonly Dictionary<(int X, int Z), List<(int Y, int Id)>> ruins = new();
    private readonly Dictionary<(int X, int Z), int> deck = new();
    private readonly List<(int X, int Z, int Width, int Depth)> footprints = [];
    private int sand, sandstone, chest;
    private ItemStack[] loot = [];

    public void OnInitialize(IWorldgenInitContext ctx)
    {
        int Block(string code) => ctx.Api.World.GetBlock(new AssetLocation(code))?.Id
            ?? throw new InvalidOperationException($"Missing Deserted Valley block {code}.");

        sand = Block("game:sand-sandstone");
        sandstone = Block("game:rock-sandstone");
        chest = Block("game:chest-east");
        loot = new[] { "game:clearquartz", "game:rope", "game:ingot-copper", "game:charcoal" }
            .Select(code => new ItemStack(ctx.Api.World.GetItem(new AssetLocation(code)))).ToArray();
        deck[(0, 0)] = Block(DynamicPlatform.CodeFor("nw").ToString());
        deck[(1, 0)] = Block(DynamicPlatform.CodeFor("ne").ToString());
        deck[(0, 1)] = Block(DynamicPlatform.CodeFor("sw").ToString());
        deck[(1, 1)] = Block(DynamicPlatform.CodeFor("se").ToString());

        // Each structure owns a separate plot. Small house ruins fit even at maximum jitter.
        var random = new Random(seed);
        var candidates = ctx.Api.Assets.GetMany("worldgen/schematics/surface/housesmall")
            .OrderBy(asset => asset.Location.ToString(), StringComparer.Ordinal)
            .Select(asset => ReadRuin(ctx.Api.World, asset))
            .OfType<Ruin>()
            .ToArray();
        if (candidates.Length < 3) throw new InvalidOperationException("The Deserted Valley requires three compatible surface ruins.");
        random.Shuffle(candidates.AsSpan());
        (int X, int Z)[] plots = [(-22, -18), (10, -18), (-6, 12)];
        for (int i = 0; i < plots.Length; i++)
        {
            var (x, z) = plots[i];
            x += random.Next(-2, 3);
            z += random.Next(-2, 3);
            var ruin = candidates[i];
            footprints.Add((x, z, ruin.Width, ruin.Depth));
            foreach (var cell in ruin.Cells)
            {
                var key = (x + cell.X, z + cell.Z);
                if (!ruins.TryGetValue(key, out var blocks)) ruins.Add(key, blocks = []);
                blocks.Add((Floor + cell.Y, cell.Id));
            }
        }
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
            var key = (dx, dz);
            bool onPlot = footprints.Any(plot => dx >= plot.X && dx < plot.X + plot.Width &&
                dz >= plot.Z && dz < plot.Z + plot.Depth);
            double radius = Math.Sqrt(dx * dx + dz * dz);
            double rise = Math.Clamp((radius - 20) / 22, 0, 1);
            int ground = onPlot || radius < 5 ? Floor : Floor + (int)Math.Round(
                24 * rise * rise + 1.5 * Math.Sin((dx + (seed & 63)) * .26) * Math.Cos(dz * .19));
            void Set(int y, int block) { pos.Y = y; ctx.BlockAccessor.SetBlock(block, pos); }
            for (int y = Floor - 12; y < ground; y++) Set(y, sandstone);
            Set(ground, sand);
            if (deck.TryGetValue(key, out int part)) Set(Floor + 1, part);
            if (ruins.TryGetValue(key, out var blocks))
                foreach (var (y, id) in blocks) Set(y, id);
            if (footprints.Any(plot => x == Township.X + plot.X + plot.Width / 2 &&
                                       z == Township.Z + plot.Z + plot.Depth / 2))
            {
                Set(Floor + 1, chest);
                Set(Floor + 2, 0);
            }
        }
    }

    internal void Furnish(ColumnGeneratedEventArgs column)
    {
        foreach (var plot in footprints)
        {
            int x = Township.X + plot.X + plot.Width / 2, z = Township.Z + plot.Z + plot.Depth / 2;
            if (x >> 5 != column.ChunkX || z >> 5 != column.ChunkZ) continue;
            var pos = new BlockPos(x, Floor + 1, z, column.Dimension.InternalId);
            var acc = column.BlockAccessor;
            if (acc.GetBlockEntity(pos) == null) acc.SpawnBlockEntity("GenericTypedContainer", pos);
            if (acc.GetBlockEntity(pos) is not BlockEntityGenericTypedContainer container) continue;
            var random = new Random(unchecked(seed ^ x * 73856093 ^ z * 19349663));
            for (int slot = 0; slot < 3; slot++)
            {
                var stack = loot[random.Next(loot.Length)].Clone();
                stack.StackSize = random.Next(1, 5);
                container.Inventory[slot].Itemstack = stack;
                container.Inventory[slot].MarkDirty();
            }
            container.MarkDirty();
        }
    }

    private static Ruin? ReadRuin(IWorldAccessor world, IAsset asset)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(asset.ToText(), new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip
            });
        }
        catch (JsonException)
        {
            return null;
        }
        using (document) return ReadRuin(world, document.RootElement);
    }

    private static Ruin? ReadRuin(IWorldAccessor world, JsonElement json)
    {
        if (json.ValueKind != JsonValueKind.Object ||
            !json.TryGetProperty("SizeX", out var sizeX) || !sizeX.TryGetInt32(out int width) ||
            !json.TryGetProperty("SizeY", out var sizeY) || !sizeY.TryGetInt32(out int height) ||
            !json.TryGetProperty("SizeZ", out var sizeZ) || !sizeZ.TryGetInt32(out int depth) ||
            width is < 1 or > 13 || depth is < 1 or > 13 || height is < 1 or > 16 ||
            !json.TryGetProperty("BlockCodes", out var blockCodes) || blockCodes.ValueKind != JsonValueKind.Object ||
            !json.TryGetProperty("Indices", out var positions) || positions.ValueKind != JsonValueKind.Array ||
            !json.TryGetProperty("BlockIds", out var blockIds) || blockIds.ValueKind != JsonValueKind.Array ||
            positions.GetArrayLength() != blockIds.GetArrayLength())
            return null;
        var palette = new Dictionary<int, int>();
        foreach (var entry in blockCodes.EnumerateObject())
        {
            if (!int.TryParse(entry.Name, out int index) || entry.Value.ValueKind != JsonValueKind.String) return null;
            var code = new AssetLocation(entry.Value.GetString());
            // Schematic markers and block entities need vanilla story-worldgen handling.
            if (code.Path.StartsWith("meta-", StringComparison.Ordinal) ||
                code.Path.StartsWith("randomizer-", StringComparison.Ordinal)) continue;
            var block = code.Path == "microblock"
                ? world.GetBlock(new AssetLocation("game:drystone-sandstone"))
                : world.GetBlock(code);
            if (block is { Id: > 0, EntityClass: null }) palette[index] = block.Id;
        }
        var cells = new List<Cell>();
        var indices = positions.EnumerateArray();
        foreach (var entry in blockIds.EnumerateArray())
        {
            if (!indices.MoveNext() || !indices.Current.TryGetInt32(out int packed) ||
                !entry.TryGetInt32(out int index)) return null;
            int x = packed & 1023, y = packed >> 20, z = packed >> 10 & 1023;
            if (x >= width || y < 0 || y >= height || z >= depth) return null;
            if (palette.TryGetValue(index, out int id)) cells.Add(new Cell(x, y, z, id));
        }
        return cells.Count >= 20 ? new Ruin(width, depth, cells) : null;
    }

    private sealed record Ruin(int Width, int Depth, List<Cell> Cells);
    private sealed record Cell(int X, int Y, int Z, int Id);
}
