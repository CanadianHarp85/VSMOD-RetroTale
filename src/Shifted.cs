using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace RetroTale;

/// <summary>
/// Rolling hills of bare gravel under vegetation too tall and dense to see through, broken by large thickets of Voidbramble.
/// </summary>
internal sealed class Shifted(int seed) : DiscTerrain(seed)
{
    private enum Growth { Open, Ferns, Reeds, Bamboo, FernTrees, Bramble }

    private int[] gravel = [], rock = [], ferns = [], reeds = [], herbs = [], bamboo = [];
    private int soil, tallFern, trunk, crown, foliage, bramble, stem;
    private (int[], int)[][] ores = [];

    protected override string Name => "Shifted";

    protected override void Resolve()
    {
        string[] stones = ["andesite", "slate", "phyllite"];
        rock = stones.Select(stone => Block("rock-" + stone)).ToArray();
        gravel = stones.Select(stone => Block("gravel-" + stone)).ToArray();
        ores = stones.Select(stone => Ores(stone, [("cassiterite", 6), ("nativecopper", 8), ("sphalerite", 5), ("bismuthinite", 5), ("quartz_nativesilver", 4),
            ("quartz_nativegold", 3), ("ilmenite", 3), ("uranium", 1), ("cinnabar", 3), (stone == "phyllite" ? "hematite" : "magnetite", 10)])).ToArray();
        // Looks like gravel, and holds enough earth for roots.
        soil = Block("muddygravel");
        ferns = [Block("fern-eaglefern"), Block("fern-deerfern"), Block("fern-cinnamonfern"), Block("fern-hartstongue")];
        tallFern = Block("tallfern");
        reeds = [Block("tallplant-papyrus-land-normal-free"), Block("tallplant-tule-land-normal-free"), Block("tallplant-coopersreed-land-normal-free"), Block("tallplant-brownsedge-land-normal-free")];
        herbs = [Block("flower-horsetail-free"), Block("flower-cowparsley-free"), Block("flower-mugwort-free")];
        bamboo = [Block("bamboo-grown-green-segment1"), Block("bamboo-grown-green-segment2"), Block("bamboo-grown-green-segment3")];
        trunk = Block("ferntree-normal-trunk");
        crown = Block("ferntree-normal-trunk-top-old");
        foliage = Block("ferntree-normal-foliage");
        bramble = Block("retrotale:voidbramble");
        stem = Block("retrotale:tanglewood");
    }

    private double Swell(double x, double z) => 7 * Noise(x, z, 47, 11) + 3 * Noise(x, z, 17, 12);

    private int Ground(int x, int z)
    {
        double height = Swell(x, z);
        // The gravel has slid into long steps that lean one way.
        double steps = Math.Abs(Noise(x + z * .4, z, 31, 13));
        if (steps < .16) height += (.16 - steps) * 26;
        return (int)Math.Round(Wild(x, z) * height);
    }

    private Growth At(int x, int z)
    {
        double wild = Wild(x, z, 9, 6);
        if (wild < 1) return Roll(x, 0, z, 21) < wild ? Growth.Ferns : Growth.Open;
        // Animal paths wind through everything, so there is always a way around.
        double path = Math.Abs(Noise(x, z, 23, 22) + .3 * Noise(x, z, 8, 23));
        if (path < .055) return Growth.Open;
        if (Noise(x, z, 41, 24) + .25 * Noise(x, z, 11, 25) > .2) return Growth.Bramble;
        double kind = Noise(x, z, 27, 26) + .3 * Noise(x, z, 9, 27);
        return kind switch { < -.38 => Growth.Bamboo, < -.02 => Growth.Reeds, < .36 => Growth.Ferns, _ => Growth.FernTrees };
    }

    protected override void Shape(int x, int z, Line line)
    {
        int ground = Ground(x, z);
        double band = Noise(x, z, 52, 31) + .2 * Noise(x, z, 9, 32);
        int stone = band < -.2 ? 0 : band < .25 ? 1 : 2;
        int depth = 3 + (int)Math.Round(1.5 * Noise(x, z, 13, 33));
        for (int y = Low; y <= ground; y++) line[y] = y > ground - depth ? gravel[stone] : Rock(stone, x, y, z);

        var growth = At(x, z);
        double roll = Roll(x, 1, z, 34), pick = Roll(x, 2, z, 35);
        int up = ground + 1;
        switch (growth)
        {
            case Growth.Bramble:
                double dense = Noise(x, z, 5, 36);
                if (roll > .93) break;
                int tall = 2 + (int)Math.Round(1.2 + 1.8 * dense);
                for (int y = 0; y < Math.Max(1, tall); y++) if (Roll(x, y, z, 37) < .94) line[up + y] = pick < .16 ? stem : bramble;
                break;
            case Growth.Ferns:
                if (roll < .62) line[up] = tallFern;
                else if (roll < .9) line[up] = ferns[(int)(pick * ferns.Length)];
                break;
            case Growth.Reeds:
                if (roll < .82) line[up] = reeds[(int)(Math.Clamp(.5 + Noise(x, z, 12, 38) * .7 + (pick - .5) * .3, 0, .999) * reeds.Length)];
                else if (roll < .92) line[up] = herbs[(int)(pick * herbs.Length)];
                break;
            case Growth.Bamboo:
                if (roll < .16)
                {
                    int height = 6 + (int)(pick * 7);
                    for (int y = 0; y < height; y++) line[up + y] = bamboo[y < height * .4 ? 0 : y < height * .75 ? 1 : 2];
                }
                else if (roll < .7) line[up] = pick < .5 ? tallFern : ferns[(int)(pick * ferns.Length)];
                break;
            case Growth.FernTrees:
                if (Trunk(x, z))
                {
                    int height = 3 + (int)(pick * 4);
                    for (int y = 0; y < height; y++) line[up + y] = trunk;
                    line[up + height] = crown;
                    line[up + height + 1] = foliage;
                }
                else if (roll < .74) line[up] = tallFern;
                else if (roll < .86) line[up] = herbs[(int)(pick * herbs.Length)];
                break;
        }
        if (line[up] != 0) line[ground] = soil;
    }

    /// <summary>At most one fern tree in each square of four blocks, so their crowns don't grow into each other.</summary>
    private bool Trunk(int x, int z)
    {
        int gx = (int)Math.Floor(x / 4.0), gz = (int)Math.Floor(z / 4.0);
        return Roll(gx, 0, gz, 39) < .6 && x == gx * 4 + (int)(Roll(gx, 0, gz, 40) * 3) && z == gz * 4 + (int)(Roll(gx, 0, gz, 41) * 3);
    }

    // A timed world carries half as much ore again.
    private int Rock(int stone, int x, int y, int z) => Vein(x, y, z, ores[stone], .2 * 1.5) is var vein and not 0 ? vein : rock[stone];

    internal override void SpawnEncounters(int dimension)
    {
        Place("retrotale:lycuv", 24, 1);
        Place("retrotale:tiollic-spiny", 20, 2);

        void Place(string code, int away, int count)
        {
            var type = world.GetEntityType(new AssetLocation(code)) ?? throw new InvalidOperationException($"Missing {code}.");
            for (int i = 0, turn = 0; i < count && turn < 24; turn++)
            {
                double angle = turn * 2.4 + Roll(turn, 0, count, 51) * 2;
                int x = (int)(Math.Cos(angle) * (away + turn / 3)), z = (int)(Math.Sin(angle) * (away + turn / 3));
                if (At(x, z) == Growth.Bramble) continue;
                DiscSpawns.Spawn(world, type, base.At(x, Ground(x, z) + 1, z, dimension));
                i++;
            }
        }
    }
}

/// <summary>Thorny tangles from the Void. They slow and scratch anything that pushes through, except what lives among them.</summary>
public sealed class BlockVoidbramble : Block
{
    private const string Key = "retrotale-bramble-scratch";

    public override void OnEntityInside(IWorldAccessor world, Entity entity, BlockPos pos)
    {
        base.OnEntityInside(world, entity, pos);
        if (world.Side != EnumAppSide.Server || entity is not EntityAgent { Alive: true } || entity is EntityLycuv ||
            entity.Properties.Attributes?["retrotaleFungal"].AsBool() == true || entity is EntityPlayer && !Senses.IsHuntable(entity, entity.Pos.Dimension)) return;
        // Standing still is safe. Pushing through is what hurts.
        long now = world.ElapsedMilliseconds, last = entity.Attributes.GetLong(Key, long.MinValue / 2);
        if (now - last is >= 0 and < 900) return;
        double x = entity.Pos.X, z = entity.Pos.Z;
        double moved = Math.Abs(x - entity.Attributes.GetDouble(Key + "-x")) + Math.Abs(z - entity.Attributes.GetDouble(Key + "-z"));
        entity.Attributes.SetLong(Key, now);
        entity.Attributes.SetDouble(Key + "-x", x);
        entity.Attributes.SetDouble(Key + "-z", z);
        if (now - last > 5000 || moved < .3) return;
        entity.ReceiveDamage(new DamageSource { Source = EnumDamageSource.Block, SourceBlock = this, SourcePos = pos.ToVec3d(), Type = EnumDamageType.PiercingAttack, KnockbackStrength = 0 }, .5f);
    }
}
