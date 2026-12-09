using Manifold.Api.Worldgen;
using System.Collections.Concurrent;
using RetroTale.Core;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace RetroTale;

internal sealed class Mycodom(int seed, DestinationDefinition definition) : IWorldgenStrategy
{
    private readonly MycodomLayout layout = new(seed);
    private readonly ConcurrentQueue<BlockPos> generatedLights = new();
    private readonly List<BlockPos> dimLights = [];
    private readonly (int X, int Z, int Radius)[] violetPonds =
        [Pond(16, 5, 40, seed), Pond(-12, 16, 41, seed), Pond(-13, -13, 42, seed), Pond(11, -18, 43, seed)];
    private int stone, earth, water, stem, blue, teal, yellow, lamp, roof, twigPlant, looseStone, boulder;
    private int[] caps = [], small = [], deck = [];
    private int[] remains = [], amethyst = [];
    private static readonly string[] Species = ["flyagaric", "blacktrumpet", "devilbolete", "chanterelle"];
    internal bool EmitsLight => lamp != 0;
    internal bool HasDimLighting => definition.Lighting is "provisional-dim" or "violet-dim";
    private bool VioletSky => definition.Lighting == "violet-dim";

    private static (int X, int Z, int Radius) Pond(int x, int z, int salt, int seed)
    {
        var random = new Random(unchecked(seed * 397 ^ salt));
        return (x + random.Next(-2, 3), z + random.Next(-2, 3), random.Next(2, 4));
    }

    public void OnInitialize(IWorldgenInitContext context)
    {
        int Block(string code) => context.Api.World.GetBlock(new AssetLocation(code))?.Id
            ?? throw new InvalidOperationException($"Missing Mycodom block {code}.");
        string palette = definition.FungalPalette switch
        {
            "violet" => "violet",
            "green" => "green",
            "blue-bluegreen-yellow" => "blue",
            _ => throw new InvalidOperationException($"Unknown Mycodom palette {definition.FungalPalette}.")
        };
        string rock = palette switch
        {
            "violet" => "shale",
            "green" => "peridotite",
            _ => "andesite"
        };
        stone = Block($"game:rock-{rock}");
        looseStone = Block($"game:loosestones-{rock}-free");
        boulder = Block($"game:looseboulders-{rock}-free");
        roof = VioletSky ? Block("retrotale:mycodom-skyceiling") : stone;
        earth = Block($"retrotale:mycodom-surface-{palette}ground");
        water = Block(VioletSky ? "retrotale:mycodom-poison" : "game:water-still-7");
        if (VioletSky)
        {
            twigPlant = Block("retrotale:violet-twigfan");
            remains = [Block("game:bonyremains-ribcage"), Block("game:drycarcass-small"), Block("game:drycarcass-medium")];
            amethyst = [Block("game:crystal-amethyst-cluster1-up"), Block("game:crystal-amethyst-cluster2-up")];
        }
        if (definition.GiantMushrooms)
        {
            stem = Block($"retrotale:mycodom-surface-{palette}stem");
            caps = Enumerable.Range(0, 4).Select(i => Block($"retrotale:mycodom-surface-{palette}cap{i}")).ToArray();
        }
        blue = Block("retrotale:mycodom-surface-blueground");
        teal = Block("retrotale:mycodom-surface-tealmoss");
        yellow = Block("retrotale:mycodom-surface-yellowmoss");
        lamp = definition.Lighting switch
        {
            "none" => 0,
            "bioluminescent" => Block("retrotale:mycodom-light-glow"),
            "provisional-dim" => Block("retrotale:mycodom-light-dim"),
            "violet-dim" => Block("retrotale:mycodom-light-violet"),
            _ => throw new InvalidOperationException($"Unknown Mycodom lighting {definition.Lighting}.")
        };
        small = Species.Select(species => Block($"game:mushroom-{species}-normal")).ToArray();
        deck = new[] { "nw", "ne", "sw", "se" }.Select(part => Block(DynamicPlatform.CodeFor(part).ToString())).ToArray();
    }

    public void GenerateColumn(IWorldgenChunkContext context)
    {
        var pos = new BlockPos(0, 0, 0, context.DimensionId);
        for (int x = context.ChunkX * 32; x < (context.ChunkX + 1) * 32; x++)
        for (int z = context.ChunkZ * 32; z < (context.ChunkZ + 1) * 32; z++)
        {
            pos.X = x;
            pos.Z = z;
            GenerateCell(x - Township.X, z - Township.Z, (height, id) =>
            {
                pos.Y = Township.Floor + height;
                if (VioletSky && id == water)
                    context.BlockAccessor.SetBlock(id, pos, BlockLayersAccess.Fluid);
                else
                    context.BlockAccessor.SetBlock(id, pos);
                if (id == lamp && lamp != 0) generatedLights.Enqueue(pos.Copy());
            });
        }
    }

    internal void TrackGeneratedLights(IBlockAccessor accessor)
    {
        while (generatedLights.TryDequeue(out var pos))
        {
            var chunk = accessor.GetChunkAtBlockPos(pos);
            if (chunk == null || accessor.GetBlock(pos).Id != lamp) continue;
            int index = ((pos.Y & 31) * 32 + (pos.Z & 31)) * 32 + (pos.X & 31);
            (chunk.LightPositions ??= []).Add(index);
            if (HasDimLighting) dimLights.Add(pos);
        }
    }

    internal HashSet<(int X, int Z)> InitializeDimLight(IBlockAccessor accessor)
    {
        var queue = new Queue<(BlockPos Pos, int Brightness)>();
        var dirty = new HashSet<IWorldChunk>();
        var columns = new HashSet<(int X, int Z)>();
        foreach (var source in dimLights)
            if (accessor.GetBlock(source).Id == lamp && accessor.GetLightLevel(source, EnumLightLevelType.OnlyBlockLight) == 0)
                queue.Enqueue((source, accessor.GetBlock(source).LightHsv[2]));
        dimLights.Clear();
        while (queue.TryDequeue(out var light))
        {
            var (pos, brightness) = light;
            var chunk = accessor.GetChunkAtBlockPos(pos);
            if (chunk == null) continue;
            int index = ((pos.Y & 31) * 32 + (pos.Z & 31)) * 32 + (pos.X & 31);
            if (chunk.Lighting.GetBlocklight(index) >= brightness) continue;
            // In VS 1.22.7 the chunk stores block brightness in the five bits above sunlight.
            chunk.Lighting.SetBlocklight(index, brightness << 5);
            dirty.Add(chunk);
            columns.Add((pos.X >> 5, pos.Z >> 5));
            if (brightness <= 1) continue;
            foreach (var face in BlockFacing.ALLFACES)
            {
                var next = pos.AddCopy(face);
                int remaining = brightness - Math.Max(1, (int)accessor.GetBlock(next).LightAbsorption);
                if (remaining > 0) queue.Enqueue((next, remaining));
            }
        }
        foreach (var chunk in dirty) chunk.MarkModified();
        return columns;
    }

    private void GenerateCell(int x, int z, Action<int, int> set)
    {
        int floor = DryFloor(x, z), ceiling = layout.Ceiling(x, z);
        bool wall = layout.Wall(x, z);
        bool pond = VioletSky && NearVioletPond(x, z, 0);
        if (pond) floor = -2;
        uint texture = layout.Hash(x, z, 20);
        for (int y = -6; y <= (wall ? ceiling + 3 : floor); y++)
            set(y, wall && definition.GiantRockPillars && y > 0 && (texture + y) % 7 == 0
                ? ((texture & 1) == 0 ? teal : yellow) : stone);
        if (wall) return;
        for (int y = ceiling; y <= ceiling + 3; y++) set(y, roof);
        if (x is 0 or 1 && z is 0 or 1) { set(1, deck[x + z * 2]); return; }
        bool pooled = VioletSky ? pond : layout.Pool(x, z);
        set(floor, definition.GiantRockPillars && texture % 9 == 0 ? teal : earth);
        if (pooled)
            for (int y = floor + 1; y <= 0; y++) set(y, water);
        if (pond) return;
        if (layout.Arrival(x, z) && (Math.Abs(x), Math.Abs(z)) != (4, 4)) return;

        bool occupied = false;
        for (int cx = (int)Math.Floor(x / 10d) - 1; cx <= (int)Math.Floor(x / 10d) + 1; cx++)
        for (int cz = (int)Math.Floor(z / 10d) - 1; cz <= (int)Math.Floor(z / 10d) + 1; cz++)
        {
            var feature = layout.Feature(cx, cz, definition.GiantRockPillars);
            if (feature.Height == 0) continue;
            int dx = x - feature.X, dz = z - feature.Z;
            if (Math.Abs(dx) > 5 || Math.Abs(dz) > 5) continue;
            int d2 = dx * dx + dz * dz;
            int top = DryFloor(feature.X, feature.Z) + feature.Height;
            if (definition.GiantRockPillars)
            {
                for (int y = floor + 1; y <= Math.Min(top, ceiling); y++)
                {
                    int width = 2 + (int)(layout.Hash(feature.X, feature.Z, y / 4 + 31) % 3);
                    if (d2 > width * width) continue;
                    if (y == floor + 1) occupied = true;
                    bool coating = d2 > (width - 1) * (width - 1) && (texture + y) % 4 != 0;
                    set(y, coating ? ((texture & 1) == 0 ? teal : yellow) : stone);
                }
            }
            else if (definition.GiantMushrooms)
            {
                int radius = feature.Kind switch { 0 => 4, 1 => 3, 2 => 3, _ => 2 };
                if (d2 <= (feature.Kind == 0 ? 1 : 0))
                {
                    occupied = true;
                    for (int y = floor + 1; y < top; y++) set(y, stem);
                }
                if (d2 <= radius * radius)
                {
                    int offset = !VioletSky && feature.Kind is 1 or 3 && d2 > radius ? 1 : 0;
                    set(top + offset, !VioletSky && lamp != 0 && texture % 6 == 0 ? lamp : caps[feature.Kind]);
                    if (feature.Kind is 0 or 2 && d2 <= (radius - 1) * (radius - 1)) set(top + 1, caps[feature.Kind]);
                }
            }
        }
        if (pooled || occupied) return;
        if (VioletSky && NearVioletPond(x, z, 2) && texture % 3 == 0)
            set(floor + 1, twigPlant);
        else if (lamp != 0 && (layout.Arrival(x, z) || texture % (definition.GiantRockPillars ? 120 : 31) == 0))
            set(floor + 1, lamp);
        else if (texture % 17 == 0) set(floor + 1, small[texture % (uint)small.Length]);
        else if (!layout.Arrival(x, z))
        {
            uint decoration = layout.Hash(x, z, 45);
            if (remains.Length > 0 && decoration % 400 == 0)
                set(floor + 1, remains[(decoration / 400) % (uint)remains.Length]);
            else if (amethyst.Length > 0 && decoration % 75 == 3 &&
                (layout.Wall(x + 3, z) || layout.Wall(x - 3, z) || layout.Wall(x, z + 3) || layout.Wall(x, z - 3)))
            {
                set(floor, stone);
                set(floor + 1, amethyst[(decoration / 75) % (uint)amethyst.Length]);
            }
            else if (decoration % 140 == 1) set(floor + 1, boulder);
            else if (decoration % 55 == 2) set(floor + 1, looseStone);
        }
    }

    private int DryFloor(int x, int z)
    {
        int height = layout.Ground(x, z);
        return VioletSky && !layout.Arrival(x, z) ? height + Math.Sign(height) : height;
    }

    private bool NearVioletPond(int x, int z, int margin)
    {
        foreach (var (cx, cz, radius) in violetPonds)
        {
            int dx = cx - x, dz = cz - z, reach = radius + margin;
            if (dx * dx + dz * dz <= reach * reach) return true;
        }
        return false;
    }
}
