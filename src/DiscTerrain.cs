using Manifold.Api.Events;
using Manifold.Api.Worldgen;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace RetroTale;

/// <summary>
/// Endless terrain for a disc. Every block follows from the seed and its own coordinates, so columns can appear in any order.
/// Heights are relative to the arrival floor, and x and z are relative to the arrival deck.
/// </summary>
internal abstract class DiscTerrain(int seed) : IWorldgenStrategy
{
    protected const int Low = -30, High = 60;
    protected readonly int seed = seed;
    protected IWorldAccessor world = null!;
    private int[] deck = [];

    /// <summary>One vertical line of blocks, solid and fluid, from Low to High.</summary>
    protected sealed class Line
    {
        internal readonly int[] Solid = new int[High - Low + 1];
        internal readonly int[] Fluid = new int[High - Low + 1];
        internal int this[int y] { get => Solid[y - Low]; set => Solid[y - Low] = value; }
        internal void Pour(int y, int id) => Fluid[y - Low] = id;
        internal bool Wet(int y) => Fluid[y - Low] != 0;
        internal void Clear() { Array.Clear(Solid); Array.Clear(Fluid); }
    }

    protected abstract string Name { get; }
    protected abstract void Resolve();
    protected abstract void Shape(int x, int z, Line line);

    /// <summary>Runs after a column exists, for block entities and decorations.</summary>
    internal virtual void Furnish(ColumnGeneratedEventArgs column) { }

    /// <summary>First inhabitants, placed when a link opens.</summary>
    internal virtual void SpawnEncounters(int dimension) { }

    protected int Block(string code) => world.GetBlock(new AssetLocation(code.Contains(':') ? code : "game:" + code))?.Id
        ?? throw new InvalidOperationException($"Missing {Name} block {code}.");

    public void OnInitialize(IWorldgenInitContext context)
    {
        world = context.Api.World;
        deck = new[] { "nw", "ne", "sw", "se" }.Select(part => Block(DynamicPlatform.CodeFor(part).ToString())).ToArray();
        Resolve();
    }

    public void GenerateColumn(IWorldgenChunkContext context)
    {
        const int bottom = Township.Floor + Low, top = Township.Floor + High;
        var chunks = new IWorldChunk?[(top >> 5) + 1];
        for (int y = bottom >> 5; y < chunks.Length; y++)
        {
            chunks[y] = world.BlockAccessor.GetChunk(context.ChunkX, y + context.DimensionId * BlockPos.DimensionBoundary / 32, context.ChunkZ);
            chunks[y]?.Unpack();
        }
        var line = new Line();
        for (int x = 0; x < 32; x++)
        for (int z = 0; z < 32; z++)
        {
            int dx = context.ChunkX * 32 + x - Township.X, dz = context.ChunkZ * 32 + z - Township.Z;
            line.Clear();
            Shape(dx, dz, line);
            if (dx is 0 or 1 && dz is 0 or 1) line[1] = deck[dx + dz * 2];
            for (int y = Low; y <= High; y++)
            {
                int solid = line[y], fluid = line.Fluid[y - Low], at = Township.Floor + y;
                if ((solid | fluid) == 0 || chunks[at >> 5] is not { } chunk) continue;
                int index = ((at & 31) * 32 + z) * 32 + x;
                if (solid != 0) chunk.Data.SetBlockUnsafe(index, solid);
                if (fluid != 0) chunk.Data.SetFluid(index, fluid);
            }
        }
        foreach (var chunk in chunks)
            if (chunk != null)
            {
                chunk.Empty = false;
                chunk.MarkModified();
            }
    }

    protected BlockPos At(int x, int y, int z, int dimension) => new(Township.X + x, Township.Floor + y, Township.Z + z, dimension);

    protected uint Hash(int x, int z, int salt) => Hash(x, 0, z, salt);
    protected uint Hash(int x, int y, int z, int salt)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + z * 668265263 + y * 1103515245 + salt * 974711 + seed * 1597334677);
            h = (h ^ (h >> 13)) * 1274126177;
            h ^= h >> 16;
            h *= 2246822519;
            return h ^ (h >> 13);
        }
    }

    /// <summary>A chance between 0 and 1 that belongs to one position.</summary>
    protected double Roll(int x, int y, int z, int salt) => Hash(x, y, z, salt) / 4294967296.0;

    private static double Ease(double t) => t * t * (3 - 2 * t);

    /// <summary>Smooth noise from -1 to 1. Scale is the size of one swell in blocks.</summary>
    protected double Noise(double x, double z, double scale, int salt)
    {
        x /= scale;
        z /= scale;
        int ix = (int)Math.Floor(x), iz = (int)Math.Floor(z);
        double fx = Ease(x - ix), fz = Ease(z - iz);
        double a = Roll(ix, 0, iz, salt), b = Roll(ix + 1, 0, iz, salt), c = Roll(ix, 0, iz + 1, salt), d = Roll(ix + 1, 0, iz + 1, salt);
        return 2 * GameMath.Lerp(GameMath.Lerp(a, b, fx), GameMath.Lerp(c, d, fx), fz) - 1;
    }

    protected double Noise(double x, double y, double z, double scale, int salt)
    {
        y /= scale;
        int iy = (int)Math.Floor(y);
        return GameMath.Lerp(Noise(x, z, scale, salt + iy * 7919), Noise(x, z, scale, salt + (iy + 1) * 7919), Ease(y - iy));
    }

    protected static double Distance(double x, double z) => Math.Sqrt((x - .5) * (x - .5) + (z - .5) * (z - .5));

    /// <summary>0 on the arrival clearing, rising to 1 as the natural terrain takes over.</summary>
    protected static double Wild(double x, double z, double clear = 7, double blend = 14) =>
        Ease(Math.Clamp((Distance(x, z) - clear) / blend, 0, 1));

    /// <summary>Which vein, if any, a rock block belongs to. Each 9-block cube may hold one round pocket.</summary>
    protected int Vein(int x, int y, int z, (int[] Grades, int Weight)[] ores, double chance)
    {
        const int size = 9;
        int cx = (int)Math.Floor(x / (double)size), cy = (int)Math.Floor(y / (double)size), cz = (int)Math.Floor(z / (double)size);
        if (ores.Length == 0 || Roll(cx, cy, cz, 901) >= chance) return 0;
        double dx = x - cx * size - 3 - 3 * Roll(cx, cy, cz, 902), dy = y - cy * size - 3 - 3 * Roll(cx, cy, cz, 903),
            dz = z - cz * size - 3 - 3 * Roll(cx, cy, cz, 904), radius = 1.5 + 1.4 * Roll(cx, cy, cz, 905);
        if (dx * dx + dy * dy * 1.6 + dz * dz > radius * radius || Roll(x, y, z, 906) < .18) return 0;
        int roll = (int)(Hash(cx, cy, cz, 907) % (uint)ores.Sum(ore => ore.Weight));
        var grades = ores.First(ore => (roll -= ore.Weight) < 0).Grades;
        // Poor ore is the most common, so later grades take a smaller share of the roll.
        double grade = Roll(cx, cy, cz, 908);
        return grades[(int)(grade * grade * grades.Length)];
    }

    /// <summary>Resolves ores such as "quartz_nativegold" with every grade the rock can hold, poorest first.</summary>
    protected (int[] Grades, int Weight)[] Ores(string rock, params (string Ore, int Weight)[] wanted) => wanted.Select(ore =>
    {
        var grades = new[] { "poor-", "medium-", "rich-", "bountiful-", "" }
            .Select(grade => world.GetBlock(new AssetLocation($"game:ore-{grade}{ore.Ore}-{rock}"))?.Id ?? 0).Where(id => id != 0).ToArray();
        return grades.Length > 0 ? (grades, ore.Weight) : throw new InvalidOperationException($"Missing {Name} ore {ore.Ore} in {rock}.");
    }).ToArray();
}

/// <summary>
/// Lights finished disc columns. Manifold leaves this to the mod. Sunlight falls from the top and bends around corners,
/// and every glowing block shines, across the borders of columns that already exist.
/// </summary>
internal sealed class DiscLight(ICoreServerAPI api)
{
    private readonly record struct Ray(int X, int Y, int Z, int Level, int Tint);
    private readonly HashSet<(int X, int Z, int Dimension)> stale = [];
    private readonly Dictionary<(int X, int Y, int Z), IWorldChunk?> chunks = [];
    private readonly HashSet<IWorldChunk> changed = [];
    private byte[] absorbs = [];

    internal void Light(int chunkX, int chunkZ, int dimension)
    {
        if (absorbs.Length == 0)
            absorbs = api.World.Blocks.Select(block => (byte)Math.Clamp(block?.LightAbsorption ?? 0, 0, 32)).ToArray();
        chunks.Clear();
        changed.Clear();
        int layers = api.World.BlockAccessor.MapSizeY / 32, sun = api.World.SunBrightness;
        int startX = chunkX * 32, startZ = chunkZ * 32;
        IWorldChunk? Chunk(int x, int y, int z)
        {
            if (y < 0 || y >= layers) return null;
            if (chunks.TryGetValue((x, y, z), out var known)) return known;
            var chunk = api.World.BlockAccessor.GetChunk(x, y + dimension * BlockPos.DimensionBoundary / 32, z);
            chunk?.Unpack();
            return chunks[(x, y, z)] = chunk;
        }
        static int Index(int x, int y, int z) => ((y & 31) * 32 + (z & 31)) * 32 + (x & 31);
        int Absorb(IWorldChunk chunk, int index) =>
            Math.Max((int)absorbs[chunk.Data.GetBlockIdUnsafe(index)], absorbs[chunk.Data.GetFluid(index)]);

        var rays = new Queue<Ray>();
        var lamps = new Queue<Ray>();
        var level = new int[32 * 32];
        Array.Fill(level, sun);
        var lowest = new int[32 * 32];
        for (int layer = layers - 1; layer >= 0; layer--)
        {
            if (Chunk(chunkX, layer, chunkZ) is not { } chunk) continue;
            changed.Add(chunk);
            if (chunk.Empty && level.All(value => value == sun))
            {
                chunk.Lighting.FillWithSunlight((ushort)sun);
                continue;
            }
            chunk.Lighting.FillWithSunlight(0);
            for (int y = 31; y >= 0; y--)
            for (int z = 0; z < 32; z++)
            for (int x = 0; x < 32; x++)
            {
                int index = (y * 32 + z) * 32 + x, column = z * 32 + x, solid = chunk.Data.GetBlockIdUnsafe(index), fluid = chunk.Data.GetFluid(index);
                if (level[column] > 0)
                {
                    chunk.Lighting.SetSunlight(index, level[column]);
                    lowest[column] = layer * 32 + y;
                    level[column] = Math.Max(0, level[column] - Math.Max((int)absorbs[solid], absorbs[fluid]));
                }
                foreach (int id in (ReadOnlySpan<int>)[solid, fluid])
                {
                    if (id == 0) continue;
                    var hsv = api.World.Blocks[id].LightHsv;
                    if (hsv[2] == 0) continue;
                    (chunk.LightPositions ??= []).Add(index);
                    lamps.Enqueue(new Ray(startX + x, layer * 32 + y, startZ + z, hsv[2], hsv[0] << 10 | hsv[1] << 16));
                }
            }
        }
        // Daylight only needs to spread sideways where a neighbour sees less of the sky.
        for (int z = 0; z < 32; z++)
        for (int x = 0; x < 32; x++)
        {
            int own = lowest[z * 32 + x], highest = own;
            if (x > 0) highest = Math.Max(highest, lowest[z * 32 + x - 1]);
            if (x < 31) highest = Math.Max(highest, lowest[z * 32 + x + 1]);
            if (z > 0) highest = Math.Max(highest, lowest[z * 32 + x - 32]);
            if (z < 31) highest = Math.Max(highest, lowest[z * 32 + x + 32]);
            for (int y = own; y <= highest; y++)
                if (Chunk(chunkX, y >> 5, chunkZ) is { } chunk) rays.Enqueue(new Ray(startX + x, y, startZ + z, chunk.Lighting.GetSunlight(Index(x, y, z)), 0));
        }
        // Exchange light with columns that were already there.
        foreach (var side in BlockFacing.HORIZONTALS)
        for (int layer = 0; layer < layers; layer++)
        {
            int ox = side.Normali.X, oz = side.Normali.Z;
            if (Chunk(chunkX, layer, chunkZ) is not { } mine || Chunk(chunkX + ox, layer, chunkZ + oz) is not { } theirs) continue;
            for (int y = 0; y < 32; y++)
            for (int i = 0; i < 32; i++)
            {
                int x = ox == 0 ? i : ox > 0 ? 31 : 0, z = oz == 0 ? i : oz > 0 ? 31 : 0;
                int a = Index(x, y, z), b = Index(x + ox, y, z + oz);
                int here = mine.Lighting.GetSunlight(a), there = theirs.Lighting.GetSunlight(b), worldY = layer * 32 + y;
                if (here > there + 1) rays.Enqueue(new Ray(startX + x, worldY, startZ + z, here, 0));
                else if (there > here + 1) rays.Enqueue(new Ray(startX + x + ox, worldY, startZ + z + oz, there, 0));
                if (theirs.Lighting.GetBlocklight(b) is > 1 and var glow)
                {
                    int light = theirs.Unpack_AndReadLight(b, out int saturation);
                    lamps.Enqueue(new Ray(startX + x + ox, worldY, startZ + z + oz, glow, (light >> 10 & 0x3f) << 10 | saturation << 16));
                }
            }
        }
        // A cell is lit when it joins the queue, so it can only join once per level.
        void Push(Queue<Ray> queue, bool sunlight, int x, int y, int z, int light, int tint)
        {
            if (Chunk(x >> 5, y >> 5, z >> 5) is not { } chunk) return;
            int index = Index(x, y, z);
            if ((sunlight ? chunk.Lighting.GetSunlight(index) : chunk.Lighting.GetBlocklight(index)) >= light) return;
            if (sunlight) chunk.Lighting.SetSunlight(index, light);
            else chunk.Lighting.SetBlocklight(index, light << 5 | tint);
            if (changed.Add(chunk)) stale.Add((x >> 5, z >> 5, dimension));
            queue.Enqueue(new Ray(x, y, z, light, tint));
        }
        void Spread(Queue<Ray> queue, bool sunlight)
        {
            while (queue.TryDequeue(out var ray))
            {
                if (Chunk(ray.X >> 5, ray.Y >> 5, ray.Z >> 5) is not { } chunk) continue;
                int index = Index(ray.X, ray.Y, ray.Z);
                if ((sunlight ? chunk.Lighting.GetSunlight(index) : chunk.Lighting.GetBlocklight(index)) != ray.Level) continue;
                // A lamp shines out of its own block however dense the block is.
                bool lamp = !sunlight && (Shines(chunk.Data.GetBlockIdUnsafe(index), ray.Level) || Shines(chunk.Data.GetFluid(index), ray.Level));
                int next = ray.Level - 1 - (lamp ? 0 : Absorb(chunk, index));
                if (next <= 0) continue;
                foreach (var face in BlockFacing.ALLNORMALI) Push(queue, sunlight, ray.X + face.X, ray.Y + face.Y, ray.Z + face.Z, next, ray.Tint);
            }
        }
        bool Shines(int id, int light) => id != 0 && api.World.Blocks[id].LightHsv[2] == light;
        foreach (var lamp in lamps.ToArray()) Push(lamps, false, lamp.X, lamp.Y, lamp.Z, lamp.Level, lamp.Tint);
        Spread(rays, true);
        Spread(lamps, false);
        foreach (var chunk in changed) chunk.MarkModified();
        stale.Remove((chunkX, chunkZ, dimension));
        chunks.Clear();
    }

    /// <summary>Players may already hold a neighbouring column whose light has since changed.</summary>
    internal void Resend()
    {
        if (stale.Count == 0) return;
        foreach (var player in api.World.AllOnlinePlayers.OfType<IServerPlayer>())
        foreach (var (x, z, dimension) in stale)
            if (player.Entity is { } entity && entity.Pos.Dimension == dimension &&
                Math.Abs((entity.Pos.AsBlockPos.X >> 5) - x) < 12 && Math.Abs((entity.Pos.AsBlockPos.Z >> 5) - z) < 12)
                api.WorldManager.ForceSendChunkColumn(player, x, z, dimension);
        stale.Clear();
    }
}
