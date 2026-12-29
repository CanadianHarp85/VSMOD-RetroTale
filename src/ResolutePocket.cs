using Manifold.Api.Events;
using Manifold.Api.Worldgen;
using RetroTale.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace RetroTale;

internal sealed class ResolutePocket(int seed, DestinationDefinition definition) : IWorldgenStrategy
{
    private const int ColiseumZ = -14, ZigguratZ = -31;
    private readonly List<(EntityProperties Type, string Role, int X, int Y, int Z)> residents = [];
    private IWorldAccessor world = null!;
    private int rock, paving, pale, metal, golden, grass, soil, wood, treeLeaves, quince, glowworm, chest, water, fern;
    private int altar;
    private int[] deck = [];
    private Item[] loot = [];
    private bool Evergrowth => definition.Id == "evergrowth";
    private readonly (int X, int Z)[] chestSites =
        definition.Id == "evergrowth" ? [(-6, -9), (7, -11), (-4, -35)] : [(-5, -20), (5, -20)];
    private static readonly (int X, int Z)[] Grove = [(-25, -6), (-30, -17), (-21, -33), (24, -30),
        (26, 9), (11, 15), (-24, 19), (21, -7), (-13, 10), (32, 13), (-16, -27), (13, -28)];

    public void OnInitialize(IWorldgenInitContext context)
    {
        world = context.Api.World;
        int Block(string code) => world.GetBlock(new AssetLocation(code))?.Id ??
            throw new InvalidOperationException($"Missing {definition.Id} block {code}.");
        rock = Block("game:rock-limestone");
        paving = Block("game:stonebricks-limestone");
        pale = Block("game:rockpolished-whitemarble");
        metal = Block("retrotale:eternity-meteoric");
        if (!Evergrowth) altar = Block("retrotale:divinealtar");
        golden = Block("retrotale:evergrowth-gilt");
        grass = Block("game:soil-medium-normal");
        soil = Block("game:soil-medium-none");
        water = Block("game:water-still-7");
        wood = Block("game:log-grown-oak-ud");
        treeLeaves = Block("game:leaves-grown-oak");
        quince = Block("retrotale:resolutequince-leaves-ripe");
        glowworm = Block("game:glowworms-base1-short");
        fern = Block("game:tallgrass-tall-free");
        chest = Block("game:chest-east");
        deck = new[] { "nw", "ne", "sw", "se" }.Select(part => Block(DynamicPlatform.CodeFor(part).ToString())).ToArray();
        loot = (Evergrowth
            ? new[] { "game:ingot-copper", "game:fruit-redapple", "game:gear-rusty" }
            : new[] { "game:ingot-meteoriciron", "game:ingot-steel", "game:gear-temporal" })
            .Select(code => world.GetItem(new AssetLocation(code)) ??
                throw new InvalidOperationException($"Missing {definition.Id} loot {code}.")).ToArray();

        string valk = world.GetEntityType(new AssetLocation("standresolute:valkoyev")) == null
            ? "retrotale:resolute-valkoyev" : "standresolute:valkoyev";
        if (Evergrowth)
        {
            Add("retrotale:archvalkoyev", "arch", -4, -34, 2);
            Add("retrotale:archvalkoyev", "arch", 4, -34, 2);
            foreach (var (x, z) in new[] { (-7, -7), (6, -10), (1, -21), (9, -14) })
                Add("retrotale:evergrowth-seraph", "seraph", x, z);
            foreach (var (x, z) in new[] { (-10, -10), (8, -12), (4, -24) })
                Add(valk, "valk", x, z);
            foreach (var (x, z) in new[] { (-17, -32), (17, -32), (0, -42) })
                Add("retrotale:tungster", "tungster", x, z);
            Add("game:semitameddeer-albinoelk-male-adult", "", -25, -16);
            Add("game:deer-moose-adult-female", "", 24, -26);
        }
        else
        {
            Add(valk, "valk", -3, -8, 1);
            Add(valk, "valk", 3, -8, 1);
            Add("retrotale:tungster", "tungster", -8, -18, 1);
            Add("retrotale:tungster", "tungster", 8, -18, 1);
        }
    }

    private void Add(string code, string role, int x, int z, int? y = null)
    {
        var type = world.GetEntityType(new AssetLocation(code)) ??
            throw new InvalidOperationException($"Missing {definition.Id} creature {code}.");
        residents.Add((type, role, x, y ?? Math.Max(0, Ground(x, z)) + 1, z));
    }

    private int Ground(int x, int z)
    {
        if (Math.Abs(x) < 3 && Math.Abs(z) < 4) return 0;
        if (Evergrowth && (Circle(x, z, 0, ColiseumZ, 16) || Math.Abs(x) <= 14 && Math.Abs(z - ZigguratZ) <= 12)) return 0;
        if (!Evergrowth && Math.Abs(x) < 13 && z is >= -33 and <= 1) return 0;
        double phase = (seed & 63) / 12d;
        return (int)Math.Round(2.2 * Math.Cos(x * .12 + phase) * Math.Sin(z * .11));
    }

    public void GenerateColumn(IWorldgenChunkContext context)
    {
        var pos = new BlockPos(0, 0, 0, context.DimensionId);
        for (int x = context.ChunkX * 32; x < (context.ChunkX + 1) * 32; x++)
        for (int z = context.ChunkZ * 32; z < (context.ChunkZ + 1) * 32; z++)
        {
            int dx = x - Township.X, dz = z - Township.Z;
            if (!Circle(dx, dz, 0, -7, 45)) continue;
            pos.X = x;
            pos.Z = z;
            int ground = Ground(dx, dz);
            bool pool = Evergrowth ? Circle(dx, dz, 23, 2, 6) : Circle(dx, dz, 22, -9, 8);
            void Set(int y, int block)
            {
                pos.Y = Township.Floor + y;
                if (block == water) context.BlockAccessor.SetBlock(block, pos, BlockLayersAccess.Fluid);
                else context.BlockAccessor.SetBlock(block, pos);
            }
            for (int y = -9; y < (pool ? -3 : ground); y++) Set(y, rock);
            if (pool)
            {
                Set(-3, soil);
                Set(-2, water);
                Set(-1, water);
            }
            else
            {
                Set(ground, grass);
                if (Math.Abs(dx) <= 2 && dz is > -7 and < 4) Set(ground, paving);
                else if (Hash(dx, dz) % 13 == 0) Set(ground + 1, fern);
            }

            if (Evergrowth) BuildEvergrowth(dx, dz, Set);
            else BuildCathedral(dx, dz, Set);
            foreach (var (tx, tz) in Evergrowth ? Grove : Grove.Where((_, i) => i % 3 == 0))
                Tree(dx, dz, tx, tz, Ground(tx, tz), false, Set);
            if (dx is 0 or 1 && dz is 0 or 1) Set(1, deck[dx + dz * 2]);
            else if (!Evergrowth && dx == 0 && dz == -28) Set(1, altar);
            else if (chestSites.Contains((dx, dz))) Set((Evergrowth && dz < -29 ? 2 : 1), chest);
        }
    }

    private void BuildEvergrowth(int x, int z, Action<int, int> set)
    {
        double ring = Math.Sqrt(x * x + (z - ColiseumZ) * (z - ColiseumZ));
        if (ring < 15)
        {
            set(0, ring < 10 ? pale : paving);
            int seats = ring switch { > 13.2 => 4, > 12.2 => 3, > 11.2 => 2, > 10.2 => 1, _ => 0 };
            if (!(Math.Abs(x) <= 2 && (z > -9 || z < -20)))
            {
                for (int y = 1; y <= seats; y++) set(y, y == seats ? pale : paving);
                if (ring > 13.75 && (x + z) % 3 == 0) set(seats + 1, golden);
            }
        }
        if (x is >= -12 and <= 12 && z is >= -41 and <= -24)
        {
            int d = Math.Max(Math.Abs(x), Math.Abs(z - ZigguratZ));
            int height = d < 4 ? 12 : d < 7 ? 8 : d < 10 ? 5 : 3;
            bool steps = Math.Abs(x) <= 2 && z > ZigguratZ;
            if (steps) height = Math.Max(1, (int)Math.Ceiling((-z - 22) * .9));
            bool inside = Math.Abs(x) < 6 && z is >= -37 and <= -29;
            bool entrance = Math.Abs(x) < 2 && z is > -32 and <= -24;
            for (int y = 1; y <= height; y++)
            {
                bool chamber = (inside || entrance) && y is >= 2 and <= 5;
                if (!chamber) set(y, y == height ? pale : paving);
            }
            if (!inside && !entrance && !steps && Hash(x, z) % 5 == 0) set(height + 1, fern);
        }
        if (Math.Abs(x) <= 2 && Math.Abs(z - ColiseumZ) <= 2)
        {
            set(0, grass);
            Tree(x, z, 0, ColiseumZ, 0, true, set);
        }
        if (Circle(x, z, 23, 2, 8) && z < 6)
        {
            bool pillar = !Circle(x, z, 23, 2, 7);
            if (pillar)
                for (int y = 0; y < 5; y++) set(y, rock);
            if (!(x is >= 20 and <= 21 && z is >= 1 and <= 3))
            {
                set(5, rock);
                set(6, grass);
                if (Hash(x, z) % 4 == 0) set(4, glowworm);
            }
        }
    }

    private void BuildCathedral(int x, int z, Action<int, int> set)
    {
        if (Math.Abs(x) <= 10 && z is >= -32 and <= -5)
        {
            set(0, metal);
            bool longWall = Math.Abs(x) == 10, end = z is -32 or -5;
            for (int y = 1; y <= 13; y++)
            {
                bool entrance = z == -5 && Math.Abs(x) <= 2 && y <= 6;
                bool slit = longWall && (z + 32) % 6 <= 1 && y is >= 5 and <= 9;
                bool roof = y == 12 - Math.Abs(x) / 2 || y > 11 && Math.Abs(x) <= 2 && end;
                if (!entrance && !slit && (roof || (longWall || end) && y <= 10))
                    set(y, metal);
            }
            if (Math.Abs(x) is >= 7 and <= 9 && z is >= -8 and <= -5)
                for (int y = 11; y <= 17; y++) set(y, metal);
            if (z == -29 && Math.Abs(x) <= 2) set(1, metal);
        }
        if (x is >= 21 and <= 32 && z is >= -18 and <= -13)
        {
            int height = Math.Max(3, 13 - Math.Abs(x - 25) - Math.Abs(z + 15));
            for (int y = 0; y <= height; y++) set(y, rock);
            if (x is >= 24 and <= 25 && z == -13)
            {
                for (int y = -1; y <= height + 1; y++) set(y, water);
            }
        }
        if (x is >= 24 and <= 25 && z == -12)
            for (int y = -1; y <= 10; y++) set(y, water);
    }

    private void Tree(int x, int z, int tx, int tz, int ground, bool fruit, Action<int, int> set)
    {
        int dx = Math.Abs(x - tx), dz = Math.Abs(z - tz);
        if (dx + dz > 3) return;
        int height = fruit ? 5 : 4 + (int)(Hash(tx, tz) % 3);
        int leaves = fruit ? quince : treeLeaves;
        if (dx == 0 && dz == 0)
            for (int y = 1; y <= height; y++) set(ground + y, wood);
        else
        {
            if (dx + dz <= 2) set(ground + height - 1, leaves);
            set(ground + height, leaves);
        }
        if (dx <= 1 && dz <= 1) set(ground + height + 1, leaves);
    }

    internal void Furnish(ColumnGeneratedEventArgs column)
    {
        if (!Evergrowth)
        {
            var shrine = new BlockPos(Township.X, Township.Floor + 1, Township.Z - 28, column.Dimension.InternalId);
            if (shrine.X >> 5 == column.ChunkX && shrine.Z >> 5 == column.ChunkZ &&
                column.BlockAccessor.GetBlock(shrine).Id == altar && column.BlockAccessor.GetBlockEntity(shrine) == null)
                column.BlockAccessor.SpawnBlockEntity(CombatShrineEntity.ClassName, shrine);
        }
        foreach (var (x, z) in chestSites)
        {
            var pos = new BlockPos(Township.X + x, Township.Floor + (Evergrowth && z < -29 ? 2 : 1),
                Township.Z + z, column.Dimension.InternalId);
            if (pos.X >> 5 != column.ChunkX || pos.Z >> 5 != column.ChunkZ) continue;
            var acc = column.BlockAccessor;
            if (acc.GetBlockEntity(pos) == null) acc.SpawnBlockEntity("GenericTypedContainer", pos);
            if (acc.GetBlockEntity(pos) is not BlockEntityGenericTypedContainer container) continue;
            var random = new Random(unchecked(seed * 397 + x * 71 + z));
            for (int i = 0; i < loot.Length; i++)
            {
                container.Inventory[i].Itemstack = new ItemStack(loot[i], 1 + random.Next(3));
                container.Inventory[i].MarkDirty();
            }
            container.MarkDirty();
        }
    }

    internal void SpawnEncounters(int dimension, ResoluteGuardians guardians)
    {
        foreach (var (type, role, x, y, z) in residents)
        {
            var entity = world.ClassRegistry.CreateEntity(type);
            var pos = new BlockPos(Township.X + x, Township.Floor + y, Township.Z + z, dimension);
            var acc = world.BlockAccessor;
            while (pos.Y < Township.Floor + 19 &&
                (acc.GetBlock(pos).SideSolid.All || acc.GetBlock(pos.UpCopy()).SideSolid.All)) pos.Y++;
            entity.Pos.SetPos(pos.X + .5, pos.Y + (role == "arch" ? .43 : .02), pos.Z + .5);
            entity.Pos.Dimension = dimension;
            if (entity is EntityAgent agent && role.Length != 0) guardians.Arrival(agent, role);
            world.SpawnEntity(entity);
        }
    }

    private uint Hash(int x, int z)
    {
        uint bas = unchecked((uint)(x * 73856093 ^ z * 19349663 ^ seed));
        return unchecked((bas ^ (bas >> 13)) * 1274126177u);
    }

    private static bool Circle(int x, int z, int cx, int cz, int radius) =>
        (x - cx) * (x - cx) + (z - cz) * (z - cz) <= radius * radius;
}
