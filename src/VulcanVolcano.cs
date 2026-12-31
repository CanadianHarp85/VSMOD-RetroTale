using Manifold.Api.Events;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace RetroTale;

/// <summary>
/// A volcano that stands above a sea of clouds. A smithing house rests on a shelf below the crater, and a tunnel leads down to a magma chamber.
/// Terrain only depends on coordinates, so every world has the same Vulcan Forge.
/// </summary>
internal sealed class VulcanVolcano() : DiscTerrain(1807)
{
    internal const int HouseZ = 8, HalfWide = 8, Deep = 12;
    private const int Lake = 31, CraterZ = -40, CloudTop = -19;
    private const double Rim = 10, Shelf = 20;
    internal static readonly (int X, int Z)[] Vents = [(-14, 3), (13, -5), (-14, 21), (15, 19)];
    /// <summary>Directions, in degrees, in which lava leaves the crater. None of them reaches the shelf.</summary>
    private static readonly double[] streams = [28, 152, 268];
    private static readonly (double X, double Y, double Z)[] stair = [(-18, 1, 13), (-18, -9, -3), (-8, -16.5, -5)];

    private int basalt, scoria, obsidian, magma, ember, lava, gravel, bricks, cracked, clinker, cobble, grate, glass, iron, slateSouth, slateNorth, ridge, torch, cloud, stones;

    protected override string Name => "Vulcan Forge";

    protected override void Resolve()
    {
        basalt = Block("rock-basalt");
        scoria = Block("rock-scoria");
        obsidian = Block("rock-obsidian");
        magma = Block("retrotale:magma");
        ember = Block("ember");
        lava = Block("lava-still-7");
        gravel = Block("gravel-basalt");
        bricks = Block("stonebricks-basalt");
        cracked = Block("crackedstonebricks-basalt");
        clinker = Block("claybricks-clinkerrough");
        cobble = Block("cobblestone-basalt");
        grate = Block("refractorybrickgrating-good-tier1");
        glass = Block("glass-plain");
        iron = Block("metalblock-new-riveted-iron");
        slateSouth = Block("slantedroofing-slate-south-free");
        slateNorth = Block("slantedroofing-slate-north-free");
        ridge = Block("slantedroofingridge-slate-we-free");
        torch = Block("torchholder-brass-filled-south");
        cloud = Block("retrotale:vulcancloud");
        stones = Block("loosestones-basalt-free");
    }

    private static double Ease(double t) => (t = Math.Clamp(t, 0, 1)) * t * (3 - 2 * t);
    private static double Gap(double ax, double az, double bx, double bz) => Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

    protected override void Shape(int x, int z, Line line)
    {
        double fromCrater = Gap(x, z, 0, CraterZ), fromShelf = Gap(x, z, 0, HouseZ + 1);
        double rough = 2.6 * Noise(x, z, 15, 11) + 1.2 * Noise(x, z, 6, 12);
        double slope = 41 - 1.04 * (fromCrater - Rim) + rough + 3 * Noise(x, z, 31, 13);
        if (fromCrater < Rim + 2) slope = Math.Max(slope, Lake + 3);
        double level = 1.6 * Noise(x, z, 9, 14) * Ease((fromShelf - 13) / 8);
        int ground = (int)Math.Round(GameMath.Lerp(level, slope, Ease((fromShelf - Shelf) / 13)));
        bool crater = fromCrater < Rim - 1 + .4 * rough;
        bool stream = !crater && Flows(x, z, fromCrater);
        if (stream && fromCrater < Rim + 4) ground = Math.Min(ground, Lake);

        for (int y = Low; y <= ground; y++) line[y] = Rock(x, y, z, fromCrater, ground);
        if (crater)
        {
            int bed = Math.Max(Lake - 9, (int)(Lake + 2 - 3.2 * (Rim - fromCrater)));
            for (int y = bed + 1; y <= High; y++) line[y] = 0;
            for (int y = bed + 1; y <= Lake; y++) line.Pour(y, lava);
            line[bed] = magma;
        }
        else if (stream && ground > CloudTop - 6)
        {
            line[ground] = 0;
            line.Pour(ground, lava);
            if (ground > Low) line[ground - 1] = magma;
        }
        else if (fromShelf < Shelf + 4 && ground >= 0 && Math.Abs(x) > 2)
        {
            if (Noise(x, z, 5, 15) > .45) line[ground] = gravel;
            if (Roll(x, 0, z, 16) < .035 && fromShelf > 6) line[ground + 1] = stones;
        }
        Chamber(x, z, line);
        foreach (var (vx, vz) in Vents) Vent(Gap(x, z, vx, vz), x, z, line);
        if (x is >= -1 and <= 2 && z is >= -2 and < HouseZ) line[0] = Roll(x, 0, z, 17) < .3 ? cracked : bricks;
        if (Math.Abs(x) <= HalfWide + 1 && z >= HouseZ - 1 && z <= HouseZ + Deep + 1) House(x, z - HouseZ, line);
        Clouds(x, z, line);
    }

    private bool Flows(int x, int z, double far)
    {
        if (far > 78) return false;
        double turn = Math.Atan2(z - CraterZ, x) * GameMath.RAD2DEG;
        foreach (double stream in streams)
        {
            double away = Math.Abs(GameMath.AngleDegDistance((float)turn, (float)(stream + 7 * Noise(far, stream, 13, 21))));
            if (away * GameMath.DEG2RAD * far < 1.5) return true;
        }
        return false;
    }

    private int Rock(int x, int y, int z, double fromCrater, int ground)
    {
        // Heat shows through the skin near the crater.
        if (y == ground && fromCrater < 26 && Roll(x, y, z, 31) < .34 * (1 - (fromCrater - Rim) / 16)) return Roll(x, y, z, 32) < .5 ? magma : ember;
        double kind = Noise(x, y, z, 9, 33) + .3 * Noise(x, y, z, 4, 34);
        return kind > .5 ? obsidian : kind < -.42 ? scoria : basalt;
    }

    private void Vent(double away, int x, int z, Line line)
    {
        if (away > 2.9) return;
        int top = away < 1.3 ? 1 : away < 2.3 ? 2 : 1;
        for (int y = 0; y <= top; y++) line[y] = away < 1.3 || Roll(x, y, z, 41) < .4 ? magma : basalt;
        line[top + 1] = 0;
        if (away < .8) line.Pour(2, lava);
        else if (away < 1.3) line[2] = basalt;
    }

    private void Chamber(int x, int z, Line line)
    {
        double cx = -1, cz = -5, away = Gap(x, z, cx, cz), rough = 1.6 * Noise(x, z, 6, 51);
        const double wide = 15;
        if (away < wide + 2)
        {
            bool shore = away > 9.5 + rough;
            int bed = shore ? -17 : -24;
            int roof = (int)Math.Round(-17 + 8.5 * Math.Sqrt(Math.Max(0, 1 - away * away / (wide * wide))) + rough - 2 * Math.Pow(Math.Max(0, Noise(x, z, 3.5, 52)), 2));
            for (int y = bed + 1; y <= roof; y++)
            {
                line[y] = 0;
                if (y <= -19) line.Pour(y, lava);
            }
            if (roof > bed) line[bed] = shore && Roll(x, 0, z, 53) > .2 ? basalt : magma;
        }
        for (int i = 0; i + 1 < stair.Length; i++)
        {
            var (ax, ay, az) = stair[i];
            var (bx, by, bz) = stair[i + 1];
            double dx = bx - ax, dz = bz - az, t = Math.Clamp(((x - ax) * dx + (z - az) * dz) / (dx * dx + dz * dz), 0, 1);
            if (Gap(x, z, ax + t * dx, az + t * dz) > 1.6) continue;
            int floor = (int)Math.Round(ay + t * (by - ay)) - 1;
            for (int y = floor + 1; y <= floor + 4; y++) if (!line.Wet(y)) line[y] = 0;
            line[floor] = (x + z & 3) == 0 && Roll(x, floor, z, 54) < .5 ? magma : cobble;
        }
    }

    /// <summary>One column of the smithing house. The front wall is at v 0 and the back wall at v 12.</summary>
    private void House(int u, int v, Line line)
    {
        int side = Math.Abs(u), slope = Math.Min(v + 1, Deep + 1 - v), roof = 5 + slope;
        for (int y = 1; y <= 16; y++) line[y] = 0;
        line[0] = bricks;
        line[roof] = v == Deep / 2 ? ridge : v < Deep / 2 ? slateSouth : slateNorth;
        if (side > HalfWide || v < 0 || v > Deep)
        {
            if (v == -1 && side == 3) line[3] = torch;
            return;
        }
        bool sideWall = side == HalfWide, frontWall = v == 0, backWall = v == Deep;
        if (sideWall || frontWall || backWall)
        {
            bool post = sideWall ? v % 4 == 0 : side % 4 == 0 && !(backWall && side == 0);
            for (int y = 1; y < roof; y++) line[y] = post ? bricks : y == 1 ? cobble : clinker;
            if (frontWall && side <= 1) for (int y = 1; y <= 3; y++) line[y] = 0;
            else if (!sideWall && side == 6) line[2] = line[3] = glass;
            else if (backWall && side <= 1) line[2] = line[3] = line[4] = glass;
            else if (sideWall && v % 4 == 2) line[4] = line[5] = glass;
            if (sideWall && v == Deep / 2) line[8] = line[9] = glass;
            return;
        }
        line[0] = side is 1 or 5 || v is 1 or 10 ? cobble : bricks;
        if (side == 3 && v is >= 3 and <= 8)
        {
            // Lava runs under the floor.
            line[0] = grate;
            line[-1] = line[-2] = 0;
            line.Pour(-2, lava);
            line[-3] = magma;
        }
        if (side == 4 && roof > 6) line[6] = iron;
        if (side == 3 && v == Deep - 1) for (int y = 4; y <= roof + 5; y++) line[y] = y == roof + 5 ? cobble : bricks;
    }

    private void Clouds(int x, int z, Line line)
    {
        double puff = Noise(x, z, 27, 61) + .5 * Noise(x, z, 10, 62);
        if (puff < -.75) return;
        double middle = CloudTop - 2 + 1.5 * Noise(x, z, 60, 63);
        for (int y = (int)Math.Round(middle - .8 - puff); y <= Math.Round(middle + 1.7 * puff + .4); y++)
            if (y > Low && line[y] == 0 && !line.Wet(y) && Gap(x, z, 0, CraterZ + 30) > 30) line[y] = cloud;
    }

    /// <summary>Everything in the house that keeps contents, relative to the arrival deck.</summary>
    internal static IEnumerable<(int X, int Y, int Z, string Code)> Fixtures()
    {
        const int hz = HouseZ;
        foreach (int v in new[] { 2, 4, 7, 9 })
        foreach (int side in new[] { -1, 1 })
        {
            // Both rows open towards the middle of the room.
            yield return (7 * side, 1, hz + v, "retrotale:vulcanbloomery-" + (side > 0 ? "east" : "west"));
            yield return (7 * side, 2, hz + v, "retrotale:vulcanbloomerychimney");
        }
        yield return (-3, 1, hz + Deep - 1, "game:forge");
        yield return (3, 1, hz + Deep - 1, "game:forge");
        yield return (0, 1, hz + Deep - 1, "retrotale:moltenfurnace");
        yield return (0, 1, hz + 6, "game:anvil-singlehorn-steel");
        foreach (int v in new[] { 3, 8 })
        {
            yield return (-4, 5, hz + v, "game:lantern-large-down");
            yield return (4, 5, hz + v, "game:lantern-large-down");
        }
        foreach (var (x, z) in new[] { (-4, 4), (5, 4), (-5, -4), (6, -4), (-11, 12), (11, 12), (-7, 24), (7, 24) })
        {
            yield return (x, 1, z, "game:stonebricks-basalt");
            yield return (x, 2, z, "game:stonebricks-basalt");
            yield return (x, 3, z, "game:lantern-large-up");
        }
    }

    internal override void Furnish(ColumnGeneratedEventArgs column)
    {
        var accessor = world.BlockAccessor;
        foreach (var (x, y, z, code) in Fixtures())
        {
            var at = At(x, y, z, column.Dimension.InternalId);
            if (at.X >> 5 != column.ChunkX || at.Z >> 5 != column.ChunkZ) continue;
            accessor.SetBlock(Block(code), at);
            VulcanForge.Kindle(world, at);
        }
    }
}
