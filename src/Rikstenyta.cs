using Manifold.Api.Events;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace RetroTale;

/// <summary>
/// Basalt and obsidian country with geodes 30 to 50 blocks across. The link's seed picks an underground world, a surface
/// world, or one where roofed halls and open valleys alternate, and whether it is one of the magmatic ones.
/// </summary>
internal sealed class Rikstenyta(int seed) : DiscTerrain(seed)
{
    internal enum Setting { Underground, Surface, Combination }

    private const int Grid = 76, Pool = -3;
    private static readonly string[] Minerals = ["amethyst", "milkyquartz", "olivine", "rosequartz", "smokyquartz"];
    private static readonly string[] Growths = ["small1", "small2", "small3", "large1", "large2", "cluster1", "cluster2"];
    private readonly record struct Geode(int X, int Z, int Radius, int Mineral, double Mouth, bool Second);

    internal Setting Kind { get; } = (Setting)((uint)seed % 3);
    internal bool Magmatic { get; } = (uint)seed / 3 % 4 == 0;
    private readonly Dictionary<(int X, int Z), Geode?> geodes = [];
    private int basalt, obsidian, gravel, rubble, lava;
    private int[] coats = [];
    private int[,] glows = new int[0, 0];
    private int[,,] crystals = new int[0, 0, 0];
    private (int[], int)[] ores = [];

    protected override string Name => "Rik'stenyta";

    protected override void Resolve()
    {
        basalt = Block("rock-basalt");
        obsidian = Block("rock-obsidian");
        gravel = Block("gravel-basalt");
        rubble = Block("crackedrock-basalt");
        lava = Block("lava-still-7");
        coats = Minerals.Select(mineral => Block($"crystallayer-{mineral}-normal")).ToArray();
        glows = new int[Minerals.Length, 6];
        crystals = new int[Minerals.Length, Growths.Length, 6];
        for (int m = 0; m < Minerals.Length; m++)
        foreach (var face in BlockFacing.ALLFACES)
        {
            glows[m, face.Index] = Block($"retrotale:glowcrystal-{Minerals[m]}-{face.Code}");
            for (int g = 0; g < Growths.Length; g++) crystals[m, g, face.Index] = Block($"crystal-{Minerals[m]}-{Growths[g]}-{face.Code}");
        }
        ores = Ores("basalt", ("nativecopper", 9), ("cassiterite", 6), ("bismuthinite", 5), ("sphalerite", 5), ("limonite", 8),
            ("quartz_nativegold", 3), ("quartz_nativesilver", 4), ("chromite", 2), ("ilmenite", 2), ("pentlandite", 2),
            ("uranium", 1), ("cinnabar", 3), ("quartz", 9), ("low-emerald", 1));
    }

    private Geode? At(int gx, int gz)
    {
        if (geodes.TryGetValue((gx, gz), out var known)) return known;
        int x = gx * Grid + (int)(Roll(gx, 0, gz, 11) * 21) - 10, z = gz * Grid + (int)(Roll(gx, 0, gz, 12) * 21) - 10;
        // The four straight ahead of the deck's sides stand closer, so the first geode is a short walk away.
        if (gx == 0) z -= Math.Sign(gz) * (Math.Abs(gz) == 1 ? 20 : 0);
        if (gz == 0) x -= Math.Sign(gx) * (Math.Abs(gx) == 1 ? 20 : 0);
        // Diameters run from 30 to 50 blocks. The eight geodes around the arrival deck always exist.
        int radius = 15 + (int)(Roll(gx, 0, gz, 13) * 11);
        bool near = Math.Abs(gx) <= 1 && Math.Abs(gz) <= 1;
        Geode? geode = gx == 0 && gz == 0 || !near && Roll(gx, 0, gz, 14) > .72 ? null
            : new Geode(x, z, radius, (int)(Hash(gx, gz, 15) % (uint)Minerals.Length),
                near ? Math.Atan2(-z, -x) : Roll(gx, 0, gz, 16) * Math.Tau, Roll(gx, 0, gz, 17) < .6);
        return geodes[(gx, gz)] = geode;
    }

    private Geode? Nearest(int x, int z)
    {
        int gx = (int)Math.Round(x / (double)Grid), gz = (int)Math.Round(z / (double)Grid);
        Geode? best = null;
        double distance = double.MaxValue;
        for (int i = -1; i <= 1; i++)
        for (int j = -1; j <= 1; j++)
            if (At(gx + i, gz + j) is { } geode && Across(geode, x, z) - geode.Radius is var gap && gap < distance)
                (best, distance) = (geode, gap);
        return distance < 14 ? best : null;
    }

    private static double Across(Geode geode, int x, int z) => Math.Sqrt((x - geode.X) * (x - geode.X) + (z - geode.Z) * (z - geode.Z));

    /// <summary>The bowl inside a geode: level with the ground at the rim and deepest in the middle.</summary>
    private static int Bowl(Geode geode, double across)
    {
        double inner = geode.Radius - 3;
        return (int)Math.Round(-.42 * inner * (1 - across * across / (inner * inner)));
    }

    /// <summary>Whether a geode has a tunnel here. One mouth of each geode near the deck faces the deck.</summary>
    private static bool Mouth(Geode geode, int x, int y, int z, double across)
    {
        if (y < 1 || y > 5 || across < geode.Radius - 6 || across > geode.Radius + 9) return false;
        for (int i = 0; i < (geode.Second ? 2 : 1); i++)
        {
            double angle = geode.Mouth + i * 2.4, dx = x - geode.X, dz = z - geode.Z;
            double along = dx * Math.Cos(angle) + dz * Math.Sin(angle), side = dx * Math.Sin(angle) - dz * Math.Cos(angle);
            if (along > 0 && side * side + (y - 2) * (y - 2) * 1.2 < 11) return true;
        }
        return false;
    }

    private static bool Hollow(Geode geode, int x, int y, int z)
    {
        double across = Across(geode, x, z), inner = geode.Radius - 3;
        return across < inner && y > Bowl(geode, across) && across * across + (y - 2) * (y - 2) < inner * inner || Mouth(geode, x, y, z, across);
    }

    /// <summary>Above 0 there is a roof overhead, and the value says how far inside its edge this is.</summary>
    private double Roofed(int x, int z) => Kind switch
    {
        Setting.Underground => 1,
        Setting.Surface => -1,
        _ => Noise(x, z, 58, 21) + .25 * Noise(x, z, 17, 22)
    };

    private int Ground(int x, int z, double wild) =>
        (int)Math.Round(wild * (5.5 * Noise(x, z, 33, 31) + 2.5 * Noise(x, z, 12, 32)));

    protected override void Shape(int x, int z, Line line)
    {
        double wild = Wild(x, z), roofed = Roofed(x, z);
        var geode = Nearest(x, z);
        double across = geode is { } near ? Across(near, x, z) : 999, gap = geode is { } g ? across - g.Radius : 999;
        double settle = wild * Math.Clamp(gap / 12, 0, 1);
        int ground = Ground(x, z, settle);
        double wall = settle < 1 ? 0 : Noise(x, z, 27, 33) + .35 * Noise(x, z, 9, 34);
        bool cliff = wall > .56;
        int ceiling = Math.Max(ground + 5, (int)Math.Round(16 + 8 * Noise(x, z, 29, 35) + 3 * Noise(x, z, 8, 36)));
        int top = ground;
        if (Kind == Setting.Underground) top = High - 14;
        else if (roofed > 0) top = ceiling + 3 + (int)(16 * Math.Min(1, roofed * 2.6)) + (int)Math.Round(2 * Noise(x, z, 11, 37));
        else if (cliff) top = ground + 2 + (int)Math.Min(24, (wall - .56) * 90);
        double crust = 0;
        if (geode is { } dome && gap < 9)
        {
            // Lumpy rock hides the round shell, and rubble has slid down around its foot.
            crust = dome.Radius + 2.6 + 3.2 * Noise(x, z, 9, 42) + 1.6 * Noise(x, z, 4, 43);
            if (across < crust) top = Math.Max(top, 2 + (int)(Math.Sqrt(crust * crust - across * across) * (.93 + .1 * Noise(x, z, 14, 44))));
            top = Math.Max(top, ground + (int)Math.Round((9 - Math.Max(gap, 0)) * (.35 + .5 * Noise(x, z, 7, 45))));
        }

        double heat = Noise(x, z, 44, 38) + (Magmatic ? .45 : -.25);
        bool pool = ground < Pool && heat > .05 && !cliff && gap > 4;
        for (int y = Low; y <= top; y++)
        {
            bool open = roofed > 0 && y > ground && y < ceiling && !cliff;
            bool shell = false;
            if (geode is { } here)
            {
                double r2 = across * across + (y - 2) * (y - 2);
                if (Hollow(here, x, y, z)) continue;
                if (gap < 9 && y > ground && roofed > 0 && y < ceiling && !cliff) open = y > top || !Crusted(here, across, y, crust, ground, gap, x, z);
                shell = r2 <= here.Radius * here.Radius;
                if (shell) open = false;
                if (shell && r2 > (here.Radius - 1.6) * (here.Radius - 1.6)) { line[y] = obsidian; continue; }
            }
            if (open) continue;
            if (y == ground && !cliff && !pool && !shell && settle > .2 && Noise(x, z, 9, 39) > .5) { line[y] = Roll(x, y, z, 40) < .3 ? rubble : gravel; continue; }
            line[y] = shell ? basalt : Rock(x, y, z, pool || heat > .55);
        }
        if (pool)
            for (int y = ground + 1; y <= Pool; y++) line.Pour(y, lava);
        // Lava runs down from the roof of the magmatic worlds into a pool.
        if (Magmatic && pool && roofed > 0 && Roll(x, 0, z, 41) < .012)
            for (int y = Pool + 1; y < ceiling; y++) line.Pour(y, lava);
        if (geode is { } lined && gap < 0) Grow(lined, x, z, line);
    }

    /// <summary>Whether the rubble around a geode fills a spot inside a roofed hall.</summary>
    private bool Crusted(Geode geode, double across, int y, double crust, int ground, double gap, int x, int z) =>
        across * across + (y - 2) * (y - 2) < crust * crust || y <= ground + (int)Math.Round((9 - Math.Max(gap, 0)) * (.35 + .5 * Noise(x, z, 7, 45)));

    private int Rock(int x, int y, int z, bool hot)
    {
        double glass = Noise(x, y, z, 15, 51) + .3 * Noise(x, y, z, 5, 52);
        if (glass > (hot ? .05 : .38)) return obsidian;
        // This is an untimed world, so it carries a tenth more ore than usual.
        return Vein(x, y, z, ores, .2 * 1.1) is var vein and not 0 ? vein : basalt;
    }

    /// <summary>Plants crystals on every inner face of a geode. They always point away from the rock that holds them.</summary>
    private void Grow(Geode geode, int x, int z, Line line)
    {
        double across = Across(geode, x, z), inner = geode.Radius - 3;
        if (across >= inner) return;
        for (int y = Bowl(geode, across) + 1; y <= geode.Radius + 2; y++)
        {
            if (!Hollow(geode, x, y, z) || Mouth(geode, x, y, z, across) || line[y] != 0) continue;
            double roll = Roll(x, y, z, 61);
            // Leave room to walk on the floor of the bowl.
            var face = Support(geode, x, y, z);
            if (face == null || roll > (face == BlockFacing.UP ? .16 : .42)) continue;
            if (across < 3) continue;
            line[y] = Roll(x, y, z, 62) < .15 ? glows[geode.Mineral, face.Index]
                : crystals[geode.Mineral, Hash(x, y, z, 63) % (uint)Growths.Length, face.Index];
        }
    }

    private static BlockFacing? Support(Geode geode, int x, int y, int z)
    {
        foreach (var face in (ReadOnlySpan<BlockFacing>)[BlockFacing.UP, BlockFacing.NORTH, BlockFacing.EAST, BlockFacing.SOUTH, BlockFacing.WEST, BlockFacing.DOWN])
        {
            var way = face.Opposite.Normali;
            if (!Hollow(geode, x + way.X, y + way.Y, z + way.Z)) return face;
        }
        return null;
    }

    /// <summary>The thin crystal coat on a geode's walls is a decoration, as it is in the game's own geodes.</summary>
    internal override void Furnish(ColumnGeneratedEventArgs column)
    {
        var pos = new BlockPos(0, 0, 0, column.Dimension.InternalId);
        for (int i = 0; i < 32; i++)
        for (int j = 0; j < 32; j++)
        {
            int x = column.ChunkX * 32 + i - Township.X, z = column.ChunkZ * 32 + j - Township.Z;
            if (Nearest(x, z) is not { } geode || Across(geode, x, z) is var across && across >= geode.Radius - 3) continue;
            for (int y = Bowl(geode, across) + 1; y <= geode.Radius + 2; y++)
            {
                if (!Hollow(geode, x, y, z) || Mouth(geode, x, y, z, across)) continue;
                foreach (var face in BlockFacing.ALLFACES)
                {
                    var way = face.Opposite.Normali;
                    if (Hollow(geode, x + way.X, y + way.Y, z + way.Z) || Roll(x + face.Index, y, z, 64) > .8) continue;
                    pos.Set(Township.X + x + way.X, Township.Floor + y + way.Y, Township.Z + z + way.Z);
                    if (pos.X >> 5 != column.ChunkX || pos.Z >> 5 != column.ChunkZ) continue;
                    column.BlockAccessor.SetDecor(world.Blocks[coats[geode.Mineral]], pos, face);
                }
            }
        }
    }

    internal override void SpawnEncounters(int dimension)
    {
        for (int gx = -1; gx <= 1; gx++)
        for (int gz = -1; gz <= 1; gz++)
        {
            if (At(gx, gz) is not { } geode || Math.Max(Math.Abs(geode.X), Math.Abs(geode.Z)) + 6 > 48) continue;
            for (int i = 0; i < 4; i++) Place("retrotale:viore", geode.X + i - 2, Bowl(geode, 2) + 1, geode.Z + 1);
        }
        void Place(string code, int x, int y, int z) =>
            DiscSpawns.Spawn(world, world.GetEntityType(new AssetLocation(code)) ?? throw new InvalidOperationException($"Missing {code}."), At(x, y, z, dimension));
    }
}
