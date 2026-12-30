using Manifold.Api.Events;
using Manifold.Api.Worldgen;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace RetroTale;

/// <summary>Meadows under flowers the size of trees, with wild bees nesting beneath the blooms.</summary>
internal sealed class Flos(int seed) : DiscTerrain(seed)
{
    private enum Kind { Daisy, Poppy, Tulip, Bell, Dahlia, Allium }

    private const int Grid = 15, Reach = 24;
    private readonly record struct Flower(int X, int Z, int Ground, int Height, double Radius, Kind Kind, int Petal, int Accent, double Angle, int Petals)
    {
        internal double Thick => .75 + Height * .035;
    }

    private static readonly string[] Colors = ["red", "orange", "yellow", "pink", "magenta", "violet", "blue", "white"];
    // Which colours each kind of flower comes in, and what it wears near the heart of the bloom.
    private static readonly (int Petal, int Accent)[][] Dress =
    [
        [(7, 7), (3, 7), (6, 7), (2, 1), (5, 3)],
        [(0, 0), (1, 2), (3, 7), (0, 1)],
        [(0, 2), (2, 2), (4, 3), (5, 5), (1, 2), (7, 3)],
        [(6, 6), (5, 6), (7, 3)],
        [(4, 3), (1, 2), (3, 7), (0, 1), (2, 7)],
        [(5, 4), (4, 3), (6, 5)]
    ];

    private readonly Dictionary<(int, int), Flower?> known = [];
    private int[] petals = [], small = [], grass = [], medium = [], high = [], preta = [];
    private int stem, leaf, pollen, rock, log, logHive;
    private int[] hives = [], skeps = [];
    private (int[], int)[] ores = [];

    protected override string Name => "Flos";

    protected override void Resolve()
    {
        petals = Colors.Select(color => Block("retrotale:giantpetal-" + color)).ToArray();
        stem = Block("retrotale:giantstem");
        leaf = Block("retrotale:giantleaf");
        pollen = Block("retrotale:giantpollen");
        small = new[] { "catmint", "cornflower", "forgetmenot", "edelweiss", "heather", "orangemallow", "wilddaisy", "westerngorse", "cowparsley", "goldenpoppy", "lilyofthevalley", "woad", "bluebell", "daffodil" }
            .Select(name => Block($"flower-{name}-free")).ToArray();
        grass = [Block("tallgrass-medium-free"), Block("tallgrass-tall-free"), Block("tallgrass-short-free")];
        medium = [Block("soil-medium-none"), Block("soil-medium-normal")];
        high = [Block("soil-compost-none"), Block("soil-compost-normal")];
        preta = [Block("soil-high-none"), Block("soil-high-normal")];
        rock = Block("rock-limestone");
        log = Block("log-grown-oak-ud");
        logHive = Block("wildbeehive-inlog-oak");
        hives = [Block("wildbeehive-large"), Block("wildbeehive-medium")];
        skeps = new[] { "north", "east", "south", "west" }.Select(side => Block("skep-reed-populated-" + side)).ToArray();
        ores = Ores("limestone", ("malachite", 6), ("hematite", 8), ("galena", 5), ("sphalerite", 5), ("quartz_nativesilver", 3), ("quartz_nativegold", 2),
            ("lapislazuli", 3), ("sulfur", 3), ("lignite", 5), ("bituminouscoal", 5), ("borax", 4), ("uranium", 1));
    }

    private int Ground(double x, double z) => (int)Math.Round(Wild(x, z) * (3.6 * Noise(x, z, 38, 11) + 1.6 * Noise(x, z, 15, 12)));

    private Flower? At(int gx, int gz)
    {
        if (known.TryGetValue((gx, gz), out var found)) return found;
        int x = gx * Grid + (int)(Roll(gx, 0, gz, 21) * 8) - 4, z = gz * Grid + (int)(Roll(gx, 0, gz, 22) * 8) - 4;
        Flower? made = null;
        if (Distance(x, z) > 11 && Roll(gx, 0, gz, 23) < .86)
        {
            var kind = (Kind)(Hash(gx, gz, 24) % 6);
            double size = Roll(gx, 0, gz, 25);
            size *= size;
            double radius = kind switch { Kind.Daisy => 4.5 + 4.5 * size, Kind.Poppy => 4 + 3.5 * size, Kind.Tulip => 3 + 2.4 * size, Kind.Bell => 3 + 1.8 * size, Kind.Dahlia => 3.4 + 2.4 * size, _ => 3.4 + 2.6 * size };
            int height = 7 + (int)(17 * (.35 * Roll(gx, 0, gz, 26) + .65 * size)) + (kind == Kind.Bell ? 5 : 0);
            var dress = Dress[(int)kind][Hash(gx, gz, 27) % (uint)Dress[(int)kind].Length];
            made = new Flower(x, z, Ground(x, z), height, radius, kind, dress.Petal, dress.Accent, Roll(gx, 0, gz, 28) * Math.Tau, 5 + (int)(Hash(gx, gz, 29) % 4) * (kind == Kind.Daisy ? 2 : 1));
        }
        return known[(gx, gz)] = made;
    }

    /// <summary>How far the stem leans at a height. Bells arch over until they hang.</summary>
    private static (double X, double Z) Lean(Flower flower, double up)
    {
        double t = up / flower.Height, lean = flower.Kind == Kind.Bell ? Math.Pow(t, 3) * flower.Radius * 1.5 : Math.Sin(t * 2.6) * 1.1;
        return (Math.Cos(flower.Angle) * lean, Math.Sin(flower.Angle) * lean);
    }

    protected override void Shape(int x, int z, Line line)
    {
        int ground = Ground(x, z);
        double rich = Noise(x, z, 21, 31) + .35 * Noise(x, z, 7, 32);
        var soil = rich > .92 ? preta : rich > .58 ? high : medium;
        int depth = 4 + (int)Math.Round(Noise(x, z, 11, 33));
        for (int y = Low; y < ground; y++) line[y] = y > ground - depth ? soil[0] : Vein(x, y, z, ores, .2 * 1.1) is var vein and not 0 ? vein : rock;
        line[ground] = soil[1];

        for (int gx = (int)Math.Round(x / (double)Grid) - 2; gx <= (int)Math.Round(x / (double)Grid) + 2; gx++)
        for (int gz = (int)Math.Round(z / (double)Grid) - 2; gz <= (int)Math.Round(z / (double)Grid) + 2; gz++)
            if (At(gx, gz) is { } flower && Math.Abs(flower.X - x) < Reach && Math.Abs(flower.Z - z) < Reach) Draw(flower, x, z, ground, line);

        if (line[ground + 1] != 0 || Distance(x, z) < 4) return;
        double roll = Roll(x, 0, z, 34);
        if (roll < .3) line[ground + 1] = small[(int)(Math.Clamp(.5 + .75 * Noise(x, z, 13, 35) + .18 * (Roll(x, 0, z, 36) - .5), 0, .999) * small.Length)];
        else if (roll < .62) line[ground + 1] = grass[(int)(Roll(x, 0, z, 37) * grass.Length)];
    }

    private void Draw(Flower flower, int x, int z, int ground, Line line)
    {
        var tip = Lean(flower, flower.Height);
        double bx = x - flower.X - tip.X, bz = z - flower.Z - tip.Z, across = Math.Sqrt(bx * bx + bz * bz);
        int crown = flower.Ground + flower.Height;
        for (int up = -2; up <= flower.Height; up++)
        {
            int y = flower.Ground + up;
            if (y <= ground) continue;
            var lean = Lean(flower, Math.Max(up, 0));
            double dx = x - flower.X - lean.X, dz = z - flower.Z - lean.Z, thick = flower.Thick * (up < 3 ? 1.35 - .1 * Math.Max(up, 0) : 1);
            if (dx * dx + dz * dz <= thick * thick) line[y] = stem;
        }
        Leaves(flower, x, z, ground, line);
        if (across > flower.Radius * 1.35 + 1) return;
        double angle = Math.Atan2(bz, bx) + flower.Angle;
        for (int y = Math.Max(ground + 1, crown - 18); y <= Math.Min(High, crown + 16); y++)
        {
            int id = Bloom(flower, across, angle, y - crown, x, z);
            if (id != 0) line[y] = id;
        }
    }

    private void Leaves(Flower flower, int x, int z, int ground, Line line)
    {
        int count = 2 + flower.Height / 9;
        for (int i = 0; i < count; i++)
        {
            double angle = flower.Angle + 1.1 + i * 2.4, up = 1 + i * flower.Height * .62 / count, length = Math.Min(9, 4 + flower.Height * .24) * (1 - .1 * i);
            var root = Lean(flower, up);
            double dx = x - flower.X - root.X, dz = z - flower.Z - root.Z;
            double along = dx * Math.Cos(angle) + dz * Math.Sin(angle), side = Math.Abs(dz * Math.Cos(angle) - dx * Math.Sin(angle));
            if (along < 0 || along > length || side > .5 + length * .2 * Math.Sin(Math.PI * Math.Pow(along / length, .8))) continue;
            // Rises from the stem, then droops at the tip. The edges fold up a little.
            double t = along / length;
            int y = flower.Ground + (int)Math.Round(up + length * (1.15 * t - 1.05 * t * t) + (side > 1.4 ? .6 : 0));
            if (y > ground && y <= High && line[y] == 0) line[y] = leaf;
        }
    }

    private int Bloom(Flower flower, double across, double angle, int up, int x, int z)
    {
        double size = flower.Radius, part = across / size;
        int petal = petals[flower.Petal], accent = petals[flower.Accent];
        double ripple = Math.Abs(Math.Cos(angle * flower.Petals / 2));
        switch (flower.Kind)
        {
            case Kind.Daisy:
                double heart = size * .27;
                if (across < heart && up >= 0 && up <= .5 + .55 * Math.Sqrt(Math.Max(0, heart * heart - across * across))) return pollen;
                if (across > size * (.5 + .5 * Math.Pow(ripple, .45))) return 0;
                return up == (int)Math.Round(size * .26 * part * part - (part > .8 ? (part - .8) * size * .5 : 0)) ? part < .5 ? accent : petal : 0;
            case Kind.Poppy:
                double bowl = size * .82 * Math.Pow(part, 2.1), slope = 1.7 * Math.Pow(part, 1.1);
                if (across < 1.3 && up is >= 0 and <= 2 || Math.Abs(across - 2.2) < .5 && up == 2 && Math.Cos(angle * 6) > 0) return pollen;
                if (part > .93 + .1 * Math.Cos(angle * flower.Petals)) return 0;
                return Math.Abs(up - bowl) < .55 + .5 * slope ? part < .4 ? accent : petal : 0;
            case Kind.Tulip:
                double tall = size * 2.1, t = up / tall, wide = size * (.42 + .58 * Math.Sin(Math.Min(1, t * 1.7) * Math.PI / 2) - .16 * Math.Max(0, t - .6));
                if (up < 0 || up > tall * (.68 + .32 * Math.Pow(Math.Abs(Math.Cos(angle * 1.5)), .7))) return 0;
                if (across < .9 && up < tall * .55) return pollen;
                return up == 0 && across < wide || Math.Abs(across - wide) < .72 ? t < .2 ? accent : petal : 0;
            case Kind.Bell:
                double drop = size * 1.9, d = -up / drop, mouth = size * (.35 + .5 * Math.Sin(Math.Min(1, d * 1.8) * Math.PI / 2) + .4 * Math.Pow(Math.Max(0, d), 4));
                if (up > 0 || d > .86 + .14 * Math.Pow(ripple, .6)) return 0;
                if (across < .8 && d is > .2 and < .95) return pollen;
                return up == 0 && across < mouth || Math.Abs(across - mouth) < .72 ? d > .8 ? accent : petal : 0;
            case Kind.Dahlia:
                double rise = up - size * .72, whole = Math.Sqrt(across * across + rise * rise * 1.25), tilt = Math.Atan2(rise, across);
                double bumps = Math.Cos(angle * 5 + Math.Floor(tilt * 3.2) * 1.3) * Math.Cos(tilt * 10);
                if (whole > size * (.88 + .15 * bumps)) return 0;
                return rise > size * .62 && across < size * .3 ? pollen : bumps > .25 ? accent : petal;
            default:
                double lift = up - size * .9, ball = Math.Sqrt(across * across + lift * lift);
                if (ball < 1.4) return stem;
                if (ball > size + .5) return 0;
                double star = Roll(x, up, z, 41);
                return ball > size - 1.1 ? star < .16 ? pollen : star < .8 ? star < .3 ? accent : petal : 0 : star < .06 ? stem : 0;
        }
    }

    /// <summary>Hangs wild hives under the blooms, and stands skeps and hollow logs in the meadow. They need block entities, so they can't be drawn.</summary>
    internal override void Furnish(ColumnGeneratedEventArgs column)
    {
        var blocks = world.BlockAccessor;
        int minX = column.ChunkX * 32 - Township.X, minZ = column.ChunkZ * 32 - Township.Z;
        bool Here(int x, int z) => x >= minX && x < minX + 32 && z >= minZ && z < minZ + 32;
        for (int gx = (int)Math.Floor(minX / (double)Grid) - 1; gx <= (minX + 32) / Grid + 1; gx++)
        for (int gz = (int)Math.Floor(minZ / (double)Grid) - 1; gz <= (minZ + 32) / Grid + 1; gz++)
        {
            if (At(gx, gz) is not { } flower) continue;
            var tip = Lean(flower, flower.Height);
            for (int i = 0; i < 2; i++)
            {
                if (Roll(gx, i, gz, 51) > (i == 0 ? .8 : .35)) continue;
                double angle = flower.Angle + 2 + i * 2.7, away = flower.Kind == Kind.Bell ? 1.4 : flower.Thick + 1.2;
                int x = (int)Math.Round(flower.X + tip.X + Math.Cos(angle) * away), z = (int)Math.Round(flower.Z + tip.Z + Math.Sin(angle) * away);
                if (!Here(x, z)) continue;
                int floor = Ground(x, z) + 4;
                for (int y = floor; y < Math.Min(High, flower.Ground + flower.Height + 4); y++)
                {
                    var above = At(x, y + 1, z, column.Dimension.InternalId);
                    if (blocks.GetBlock(above).Id == 0 || blocks.GetBlock(above.DownCopy()).Id != 0) continue;
                    blocks.SetBlock(hives[Roll(gx, i, gz, 52) < .6 ? 0 : 1], above.DownCopy());
                    break;
                }
            }
            // Something for keepers: a skep or a hollow stump between the flowers.
            double extra = Roll(gx, 0, gz, 53);
            int sx = flower.X + 5 + (int)(3 * Roll(gx, 0, gz, 54)), sz = flower.Z - 4 - (int)(3 * Roll(gx, 0, gz, 55)), up = Ground(sx, sz) + 1;
            if (extra > .45 || !Here(sx, sz) || Distance(sx, sz) < 7) continue;
            bool stump = extra < .2;
            for (int y = 0; y < (stump ? 3 : 1); y++)
                blocks.SetBlock(stump ? y == 1 ? logHive : log : skeps[Hash(gx, gz, 56) % 4], At(sx, up + y, sz, column.Dimension.InternalId));
        }
    }
}
