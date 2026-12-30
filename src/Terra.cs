using Manifold.Api.Worldgen;
using Vintagestory.API.Common;

namespace RetroTale;

/// <summary>Bare hills of bauxite, chalk and limestone over clayverns, wide caverns made of clay in every color.</summary>
internal sealed class Terra(int seed) : DiscTerrain(seed)
{
    private const int Cell = 38, Shell = 4;
    private readonly record struct Cavern(double X, double Y, double Z, double Wide, double Tall, double Floor, int Tint, bool Open);
    /// <summary>A round passage between two points. Its floor is flat enough to walk on.</summary>
    private readonly record struct Passage(double X, double Y, double Z, double Dx, double Dy, double Dz, double Radius)
    {
        internal double From(double x, double z) => Math.Clamp(((x - X) * Dx + (z - Z) * Dz) / (Dx * Dx + Dz * Dz), 0, 1);
    }

    private readonly Dictionary<(int, int), Cavern?> known = [];
    private readonly Dictionary<(int, int), Passage[]> ways = [];
    private int[] rocks = [], gravels = [], stones = [], clays = [], raw = [];
    private (int[], int)[][] ores = [];
    private int granite;
    private int[] tin = [];

    protected override string Name => "Terra";

    protected override void Resolve()
    {
        string[] names = ["limestone", "chalk", "bauxite"];
        rocks = names.Select(name => Block("rock-" + name)).ToArray();
        gravels = names.Select(name => Block("gravel-" + name)).ToArray();
        stones = names.Select(name => Block($"loosestones-{name}-free")).ToArray();
        // In the order of a sunset, so neighbouring bands of a wall go together.
        clays = new[] { "game:hardenedclay-blue", "cavernclay-violet", "cavernclay-pink", "cavernclay-white", "cavernclay-cream", "cavernclay-yellow", "cavernclay-orange", "game:hardenedclay-red",
                "game:hardenedclay-brown", "cavernclay-tan", "game:hardenedclay-fire", "cavernclay-green", "cavernclay-gray", "cavernclay-black" }
            .Select(code => Block(code.Contains(':') ? code : "retrotale:" + code)).ToArray();
        raw = new[] { "blue", "fire", "red" }.Select(name => Block($"rawclay-{name}-none")).ToArray();
        // No copper, iron, silver or gold here. Bauxite can't hold coal, so its veins are few.
        (string, int)[] coal = [("lignite", 10), ("bituminouscoal", 12), ("anthracite", 7), ("sulfur", 1), ("borax", 1)];
        ores = [Ores("limestone", coal), Ores("chalk", coal), Ores("bauxite", ("lapislazuli", 1), ("flint", 2))];
        granite = Block("rock-granite");
        tin = new[] { "poor", "medium", "rich", "bountiful" }.Select(grade => Block($"ore-{grade}-cassiterite-granite")).ToArray();
    }

    private int Ground(double x, double z)
    {
        double wild = Wild(x, z), hill = Math.Max(0, Noise(x, z, 44, 11) + .35 * Noise(x, z, 17, 12) - .05);
        double height = 1.6 * Noise(x, z, 19, 13) + 34 * Math.Pow(hill, 1.25);
        // Hard beds stand out as terraces.
        double step = 5, bed = Math.Floor(height / step), rest = height / step - bed;
        return (int)Math.Round(wild * (height > step ? (bed + Math.Clamp((rest - .55) / .45, 0, 1)) * step : height));
    }

    private int Rock(int x, int y, int z)
    {
        double bed = y + 5 * Noise(x, z, 30, 21) + 26 * Noise(x, z, 70, 22) + 1.2 * Noise(x, y, z, 6, 23);
        int layer = (int)Math.Floor(bed / 8);
        return ((layer % 3) + 3) % 3;
    }

    private Cavern? At(int gx, int gz)
    {
        if (known.TryGetValue((gx, gz), out var found)) return found;
        Cavern? made = null;
        if (Roll(gx, 0, gz, 31) < .85)
        {
            double x = gx * Cell + 19 + 10 * (Roll(gx, 0, gz, 32) - .5), z = gz * Cell + 19 + 10 * (Roll(gx, 0, gz, 33) - .5), size = Roll(gx, 0, gz, 34);
            double wide = 12 + 6 * size, tall = 8 + 4 * size, y = -15 + Math.Min(9, Math.Max(0, Ground(x, z)) * .4);
            made = new Cavern(x, y, z, wide, tall, Math.Max(Low + 4, y - tall * .62), (int)(Hash(gx, gz, 35) % 14), Roll(gx, 0, gz, 36) < .4 && Distance(x, z) > 16);
        }
        return known[(gx, gz)] = made;
    }

    /// <summary>The way up to daylight from a cavern, and its passages to the neighbours in the east and south.</summary>
    private Passage[] Ways(int gx, int gz)
    {
        if (ways.TryGetValue((gx, gz), out var found)) return found;
        var list = new List<Passage>();
        if (At(gx, gz) is { } cavern)
        {
            // Of eight directions, the lowest mouth makes the gentlest climb.
            double turn = Roll(gx, 0, gz, 41) * Math.Tau, reach = cavern.Wide + 15;
            var (mx, mz) = Enumerable.Range(0, 8).Select(i => (X: cavern.X + Math.Cos(turn + i * Math.PI / 4) * reach, Z: cavern.Z + Math.Sin(turn + i * Math.PI / 4) * reach))
                .Where(at => Distance(at.X, at.Z) > 9).MinBy(at => Math.Abs(Ground(at.X, at.Z)));
            double sx = cavern.X + (mx - cavern.X) * .28, sz = cavern.Z + (mz - cavern.Z) * .28;
            list.Add(new Passage(sx, cavern.Floor, sz, mx - sx, Ground(mx, mz) - cavern.Floor, mz - sz, 3));
            foreach (var (ox, oz) in new[] { (1, 0), (0, 1) })
                if (At(gx + ox, gz + oz) is { } next)
                    list.Add(new Passage(cavern.X, cavern.Floor, cavern.Z, next.X - cavern.X, next.Floor - cavern.Floor, next.Z - cavern.Z, 2.6));
        }
        return ways[(gx, gz)] = [.. list];
    }

    protected override void Shape(int x, int z, Line line)
    {
        int ground = Ground(x, z), top = ground + Shell;
        Span<double> gap = stackalloc double[High - Low + 1];
        gap.Fill(99);
        int tint = 0;
        double nearest = double.MaxValue;
        int cx = (int)Math.Floor(x / (double)Cell), cz = (int)Math.Floor(z / (double)Cell);
        for (int gx = cx - 2; gx <= cx + 1; gx++)
        for (int gz = cz - 2; gz <= cz + 1; gz++)
        {
            if (At(gx, gz) is { } cavern)
            {
                double away = Math.Sqrt((x - cavern.X) * (x - cavern.X) + (z - cavern.Z) * (z - cavern.Z));
                if (away < nearest) (nearest, tint) = (away, cavern.Tint);
                if (away < cavern.Wide + Shell + 4) Hollow(cavern, away, x, z, gap);
            }
            foreach (var way in Ways(gx, gz)) Bore(way, x, z, gap);
        }
        double skin = Shell - 1 + Noise(x, z, 6, 52);
        double sway = 7 * Noise(x, z, 24, 53) + 2.5 * Noise(x, z, 9, 54);
        for (int y = Low; y <= ground; y++)
        {
            double edge = gap[y - Low];
            if (edge < 0 && y > Low + 1) continue;
            if (edge < skin && y > Low) line[y] = Clay(x, y, z, tint, sway);
            else if (Tin(x, y, z) is var found and not 0) line[y] = found;
            else
            {
                int rock = Rock(x, y, z);
                line[y] = Vein(x, y, z, ores[rock], .62) is var vein and not 0 ? vein : rocks[rock];
            }
        }
        if (gap[ground - Low] < 0 || Distance(x, z) < 3) return;
        int face = Array.IndexOf(rocks, line[ground]);
        if (face < 0) return;
        double scree = Noise(x, z, 9, 55);
        if (scree > .45) line[ground] = gravels[face];
        if (Roll(x, 0, z, 56) < (scree > .2 ? .09 : .02)) line[ground + 1] = stones[face];
    }

    /// <summary>Lowers the distance to open air near one cavern. Values under zero are air.</summary>
    private void Hollow(Cavern cavern, double away, int x, int z, Span<double> gap)
    {
        double rough = 2.4 * Noise(x, z, 9, 61), drip = Math.Pow(Math.Max(0, Noise(x, z, 3.4, 62)), 2) * 8, mound = 1.5 * Noise(x, z, 8, 63);
        // Clay pillars stand between floor and roof and widen at both ends.
        double pillar = double.MaxValue, girth = 0;
        const int spread = 11;
        int px = (int)Math.Floor(x / (double)spread), pz = (int)Math.Floor(z / (double)spread);
        for (int i = px - 1; i <= px + 1; i++)
        for (int k = pz - 1; k <= pz + 1; k++)
        {
            if (Roll(i, 0, k, 64) > .5) continue;
            double dx = x - i * spread - 11 * Roll(i, 0, k, 65), dz = z - k * spread - 11 * Roll(i, 0, k, 66), far = Math.Sqrt(dx * dx + dz * dz);
            if (far < pillar) (pillar, girth) = (far, 1 + 1.1 * Roll(i, 0, k, 67));
        }
        for (int y = Low; y <= High; y++)
        {
            double up = y - cavern.Y, part = Math.Sqrt(Math.Pow(away / cavern.Wide, 2) + Math.Pow(up / cavern.Tall, 2));
            double d = (part - 1) * (up > 0 && away < cavern.Wide * .5 ? cavern.Tall : (cavern.Wide + cavern.Tall) / 2) + rough + (up > 0 ? drip : 0);
            d = Math.Max(d, cavern.Floor + mound - y + .5);
            double middle = Math.Abs(up + cavern.Tall * .2) / cavern.Tall;
            d = Math.Max(d, girth * (1 + 1.6 * middle * middle * middle) - pillar);
            // A hole in the roof lets the sun in.
            if (cavern.Open && up > 0) d = Math.Min(d, away - 3.6 - .06 * up + .5 * rough);
            gap[y - Low] = Math.Min(gap[y - Low], d);
        }
    }

    private void Bore(Passage way, int x, int z, Span<double> gap)
    {
        double t = way.From(x, z), dx = x - way.X - t * way.Dx, dz = z - way.Z - t * way.Dz, side = Math.Sqrt(dx * dx + dz * dz);
        if (side > way.Radius + Shell + 2) return;
        double floor = way.Y + t * way.Dy, wobble = .5 * Noise(x, z, 5, 71);
        for (int y = Low; y <= High; y++)
        {
            double up = y - floor;
            double d = Math.Max(Math.Sqrt(side * side + Math.Pow(up - 2, 2) * .75) - way.Radius + wobble, .5 - up);
            gap[y - Low] = Math.Min(gap[y - Low], d);
        }
    }

    private int Clay(int x, int y, int z, int tint, double sway)
    {
        // Pockets of ordinary clay can be dug for pottery.
        if (Noise(x, y, z, 5, 81) > .52) return raw[Hash((int)Math.Floor(x / 14.0), (int)Math.Floor(z / 14.0), 82) % 3];
        double band = (y + sway) / 2.4 + .8 * Noise(x, y, z, 11, 83);
        return clays[(int)(((tint + (long)Math.Floor(band)) % clays.Length + clays.Length) % clays.Length)];
    }

    /// <summary>Tin only forms in hard rock, so it comes in knots of granite, richest at the heart.</summary>
    private int Tin(int x, int y, int z)
    {
        const int size = 15;
        int cx = (int)Math.Floor(x / (double)size), cy = (int)Math.Floor(y / (double)size), cz = (int)Math.Floor(z / (double)size);
        if (Roll(cx, cy, cz, 91) > .6) return 0;
        double radius = 2.4 + 2.2 * Roll(cx, cy, cz, 92), room = size - 2 * radius;
        double dx = x - cx * size - radius - room * Roll(cx, cy, cz, 93), dy = y - cy * size - radius - room * Roll(cx, cy, cz, 94), dz = z - cz * size - radius - room * Roll(cx, cy, cz, 95);
        double part = Math.Sqrt(dx * dx + dy * dy * 1.3 + dz * dz) / radius + .3 * (Roll(x, y, z, 96) - .5);
        if (part > 1) return 0;
        if (Roll(x, y, z, 97) > .75 - .35 * part) return granite;
        double grade = (1 - part) * .75 + .4 * Roll(cx, cy, cz, 98);
        return tin[Math.Clamp((int)(grade * 4), 0, 3)];
    }
}
