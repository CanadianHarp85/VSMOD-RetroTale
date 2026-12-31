using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace RetroTale;

/// <summary>
/// A lake of lava crossed by jumping between pillars, with lavafalls and burnt ruins on the larger islands.
/// Three links in four lead underground and one leads to the surface.
/// </summary>
internal sealed class Canaglia(int seed) : DiscTerrain(seed)
{
    internal enum Setting { Underground, Surface }

    // Lava stands at Shore. The deck and the first ring of pillars are a few blocks above it.
    private const int Shore = -5, Bed = -12, PillarGrid = 8, RuinGrid = 60, FallGrid = 30, RuinReach = 11;
    private readonly record struct Pillar(double X, double Z, double Radius, int Top);
    private readonly record struct Ruin(int X, int Z, int Top, int HalfX, int HalfZ, int Door);
    private readonly record struct Fall(double X, double Z, double Radius, int Spire);

    internal Setting Kind { get; } = (uint)seed % 4 == 3 ? Setting.Surface : Setting.Underground;
    private int basalt, obsidian, scoria, magma, ember, lava, falling, brick, cracked, aged, cobble, skull;
    private (int[], int)[] ores = [];

    protected override string Name => "Canaglia";

    protected override void Resolve()
    {
        basalt = Block("rock-basalt");
        obsidian = Block("rock-obsidian");
        scoria = Block("rock-scoria");
        magma = Block("retrotale:magma");
        ember = Block("ember");
        lava = Block("lava-still-7");
        falling = Block("lava-d-7");
        brick = Block("stonebricks-basalt");
        cracked = Block("crackedstonebricks-basalt");
        aged = Block("agedstonebricks-basalt");
        cobble = Block("cobblestone-basalt");
        skull = Block("cobbleskull-basalt");
        ores = Ores("basalt", ("limonite", 14), ("nativecopper", 7), ("cassiterite", 4), ("quartz_nativegold", 4), ("quartz_nativesilver", 3),
            ("cinnabar", 4), ("bismuthinite", 3), ("sphalerite", 3), ("pentlandite", 3), ("chromite", 2), ("ilmenite", 2), ("uranium", 1));
    }

    /// <summary>The gentle rise and fall that keeps neighbouring pillars within one jump of each other.</summary>
    private int Level(double x, double z) => (int)Math.Round(Wild(x, z, 6, 12) * (1.6 * Noise(x, z, 26, 71) + 1.8 * Noise(x, z, 61, 72)));

    private Pillar? PillarAt(int gx, int gz)
    {
        if (Roll(gx, 0, gz, 73) < .05) return null;
        // Every second row is shifted half a step so the pillars don't line up like a chessboard.
        double x = gx * PillarGrid + (gz % 2 == 0 ? 0 : PillarGrid / 2) + 2.6 * Roll(gx, 0, gz, 74) - 1.3, z = gz * PillarGrid + 2.6 * Roll(gx, 0, gz, 75) - 1.3;
        return new Pillar(x, z, 2.2 + 1.3 * Roll(gx, 0, gz, 76), Level(x, z) + (Roll(gx, 0, gz, 77) < .22 ? 1 : 0));
    }

    private Ruin? RuinAt(int gx, int gz)
    {
        if (gx == 0 && gz == 0 || Math.Abs(gx) + Math.Abs(gz) != 1 && Roll(gx, 0, gz, 81) > .7) return null;
        int x = gx * RuinGrid + (int)(Roll(gx, 0, gz, 82) * 17) - 8, z = gz * RuinGrid + (int)(Roll(gx, 0, gz, 83) * 17) - 8;
        // The nearest ruins can be seen from the deck.
        if (Math.Abs(gx) + Math.Abs(gz) == 1) { x -= gx * 24; z -= gz * 24; }
        return new Ruin(x, z, Level(x, z) + 1, 4 + (int)(Roll(gx, 0, gz, 84) * 3), 4 + (int)(Roll(gx, 0, gz, 85) * 3), (int)(Hash(gx, gz, 86) % 4));
    }

    private Fall? FallAt(int gx, int gz)
    {
        double x = gx * FallGrid + 16 * Roll(gx, 0, gz, 91) - 8, z = gz * FallGrid + 16 * Roll(gx, 0, gz, 92) - 8;
        return Roll(gx, 0, gz, 93) > .62 || Distance(x, z) < 15 ? null
            : new Fall(x, z, .8 + 1.1 * Roll(gx, 0, gz, 94), 13 + (int)(12 * Roll(gx, 0, gz, 95)));
    }

    private static int Cell(int value, int size) => (int)Math.Round(value / (double)size);
    private static double Gap(double ax, double az, double bx, double bz) => Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

    protected override void Shape(int x, int z, Line line)
    {
        double wild = Wild(x, z, 7, 10), arrival = Distance(x, z);
        for (int y = Low; y <= Bed; y++) line[y] = Rock(x, y, z);

        int top = int.MinValue;
        double swell = Noise(x, z, 6, 78) * .8;
        if (arrival < 5 + swell) top = 0;
        for (int gx = Cell(x, PillarGrid) - 2; gx <= Cell(x, PillarGrid) + 1; gx++)
        for (int gz = Cell(z, PillarGrid) - 1; gz <= Cell(z, PillarGrid) + 1; gz++)
            if (PillarAt(gx, gz) is { } pillar && Gap(x, z, pillar.X, pillar.Z) < pillar.Radius + .5 * swell) top = Math.Max(top, pillar.Top);
        // Broad islands break up the pillars.
        if (wild == 1 && Noise(x, z, 24, 79) + .25 * Noise(x, z, 7, 80) > .86) top = Math.Max(top, Level(x, z) + 1);

        Ruin? site = null;
        for (int gx = Cell(x, RuinGrid) - 1; gx <= Cell(x, RuinGrid) + 1; gx++)
        for (int gz = Cell(z, RuinGrid) - 1; gz <= Cell(z, RuinGrid) + 1; gz++)
            if (RuinAt(gx, gz) is { } ruin && Gap(x, z, ruin.X, ruin.Z) < RuinReach + 1.5 * swell) (site, top) = (ruin, ruin.Top);

        // Thick columns carry the roof. On the surface they stand free as spires.
        double column = site != null || arrival < 16 ? 0 : Noise(x, z, 19, 87) + .3 * Noise(x, z, 6, 88);
        bool pillared = column > .68;
        int ceiling = 17 + (int)Math.Round(8 * Noise(x, z, 27, 89) + 4 * Math.Abs(Noise(x, z, 5, 90)) * -1);
        if (pillared) top = Kind == Setting.Underground ? High - 14 : Math.Max(top, (int)Math.Min(30, 6 + (column - .68) * 110));

        for (int y = Bed + 1; y <= top; y++) line[y] = Rock(x, y, z);
        if (top > Shore && !pillared && site == null && arrival > 5 && Roll(x, top, z, 96) < .035) line[top] = Roll(x, top, z, 97) < .45 ? ember : magma;
        for (int y = Math.Max(Bed, top) + 1; y <= Shore; y++) line.Pour(y, lava);
        if (Kind == Setting.Underground)
            for (int y = Math.Max(ceiling, top + 1); y <= High - 14; y++) line[y] = Rock(x, y, z);
        if (site is { } place) Build(place, x, z, line);

        if (pillared || site != null) return;
        for (int gx = Cell(x, FallGrid) - 1; gx <= Cell(x, FallGrid) + 1; gx++)
        for (int gz = Cell(z, FallGrid) - 1; gz <= Cell(z, FallGrid) + 1; gz++)
            if (FallAt(gx, gz) is { } fall) Drop(fall, x, z, ceiling, line);
    }

    /// <summary>Underground, lava falls from the roof. On the surface it wells up in a spire and runs down its sides.</summary>
    private void Drop(Fall fall, int x, int z, int ceiling, Line line)
    {
        double away = Gap(x, z, fall.X, fall.Z);
        if (Kind == Setting.Underground)
        {
            if (away >= fall.Radius) return;
            for (int y = Shore + 1; y < ceiling; y++) line[y] = 0;
            for (int y = Bed + 1; y <= Shore; y++) { line[y] = 0; line.Pour(y, lava); }
            for (int y = Shore + 1; y < ceiling; y++) line.Pour(y, falling);
            line[ceiling] = 0;
            line.Pour(ceiling, lava);
            return;
        }
        double radius = fall.Radius + 2.3;
        if (away >= radius + 1.1) return;
        // Lava runs down about half of the spire's four sides.
        double sx = x - fall.X, sz = z - fall.Z;
        int side = Math.Abs(sx) > Math.Abs(sz) ? sx > 0 ? 0 : 1 : sz > 0 ? 2 : 3;
        double across = Roll((int)fall.X, side, (int)fall.Z, 99) < .55 ? Math.Min(Math.Abs(sx), Math.Abs(sz)) : 9;
        if (away >= radius)
        {
            if (across > .8) return;
            for (int y = Shore + 1; y <= fall.Spire; y++) { line[y] = 0; line.Pour(y, falling); }
            for (int y = Bed + 1; y <= Shore; y++) { line[y] = 0; line.Pour(y, lava); }
            return;
        }
        bool spring = away < 1.2 || across < .8;
        for (int y = Bed + 1; y <= fall.Spire + (spring ? -1 : Roll(x, 0, z, 98) < .5 ? 1 : 0); y++) line[y] = Rock(x, y, z);
        if (!spring) return;
        line[fall.Spire] = 0;
        line.Pour(fall.Spire, lava);
    }

    /// <summary>A roofless hall with broken walls, corner posts capped with embers and a burning hearth.</summary>
    private void Build(Ruin ruin, int x, int z, Line line)
    {
        int dx = x - ruin.X, dz = z - ruin.Z, ax = Math.Abs(dx), az = Math.Abs(dz), floor = ruin.Top;
        if (ax > ruin.HalfX || az > ruin.HalfZ) return;
        int Brick(int y) => Roll(x, y, z, 101) switch { < .42 => brick, < .66 => cracked, < .86 => aged, < .97 => cobble, _ => skull };
        line[floor] = Roll(x, 0, z, 102) < .12 ? ember : Brick(floor);
        bool wallX = ax == ruin.HalfX, wallZ = az == ruin.HalfZ;
        if (wallX && wallZ)
        {
            int height = 3 + (int)(4 * Roll(x, 0, z, 103));
            for (int y = 1; y <= height; y++) line[floor + y] = Brick(floor + y);
            line[floor + height + 1] = ember;
        }
        else if (wallX || wallZ)
        {
            // One side has a doorway, and time has worn the rest down unevenly.
            bool door = ruin.Door switch { 0 => dx == ruin.HalfX && az < 2, 1 => dx == -ruin.HalfX && az < 2, 2 => dz == ruin.HalfZ && ax < 2, _ => dz == -ruin.HalfZ && ax < 2 };
            int height = door ? 0 : (int)Math.Round(2.4 + 2.6 * Noise(x, z, 3.5, 104));
            for (int y = 1; y <= height; y++)
                if (Roll(x, y, z, 105) > .06) line[floor + y] = y == 2 && (dx + dz) % 3 == 0 ? 0 : Brick(floor + y);
        }
        else if (ax <= 1 && az <= 1) line[floor + 1] = dx == 0 && dz == 0 || (ax + az) == 1 ? ember : cobble;
        else if (Roll(x, 0, z, 106) < .05) line[floor + 1] = cobble;
    }

    private int Rock(int x, int y, int z)
    {
        double glass = Noise(x, y, z, 11, 111) + .3 * Noise(x, y, z, 4, 112);
        // Rock close to the lake is laced with magma.
        if (y > Bed && y <= Shore + 3 && Roll(x, y, z, 113) < (Shore + 4 - y) * .045) return magma;
        if (glass > .42) return obsidian;
        if (glass < -.5) return scoria;
        // A timed world carries half as much ore again.
        return Vein(x, y, z, ores, .2 * 1.5) is var vein and not 0 ? vein : basalt;
    }

    internal override void SpawnEncounters(int dimension)
    {
        var type = world.GetEntityType(new AssetLocation("retrotale:embergloss")) ?? throw new InvalidOperationException("Missing Embergloss.");
        for (int gx = -1; gx <= 1; gx++)
        for (int gz = -1; gz <= 1; gz++)
        {
            if (RuinAt(gx, gz) is not { } ruin || Math.Max(Math.Abs(ruin.X), Math.Abs(ruin.Z)) > 42) continue;
            DiscSpawns.Spawn(world, type, At(ruin.X + 2, ruin.Top + 1, ruin.Z + 2, dimension));
            DiscSpawns.Spawn(world, type, At(ruin.X - 2, ruin.Top + 1, ruin.Z - 2, dimension));
        }
    }
}

/// <summary>A burnt husk that hunts Seraphs, Valkoyev and rust creatures alike. Fire and lava do nothing to it.</summary>
public sealed class EntityEmbergloss : EntityAgent
{
    private float smoke;

    public override byte[]? LightHsv { get; set; } = [4, 7, 7];

    public override bool ShouldReceiveDamage(DamageSource damage, float amount) =>
        damage.Type is not (EnumDamageType.Fire or EnumDamageType.Heat or EnumDamageType.Lava) && base.ShouldReceiveDamage(damage, amount);

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (IsOnFire && World.Side == EnumAppSide.Server) IsOnFire = false;
        if (World.Side != EnumAppSide.Client || !Alive) return;
        smoke -= dt;
        if (smoke > 0) return;
        smoke = .22f;
        var at = Pos.XYZ;
        World.SpawnParticles(1, ColorUtil.ToRgba(230, 40, 130, 255), at.AddCopy(-.3, .3, -.3), at.AddCopy(.3, 1.6, .3),
            new Vec3f(-.1f, .1f, -.1f), new Vec3f(.1f, .5f, .1f), .9f, -.03f, .22f, EnumParticleModel.Quad);
    }
}
