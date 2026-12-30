using Manifold.Api.Worldgen;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;

namespace RetroTale;

internal sealed class Losting(int seed) : IWorldgenStrategy
{
    private IWorldAccessor world = null!;
    private int soil, rock, wood, leaves, weed;
    private int[] deck = [];

    public void OnInitialize(IWorldgenInitContext context)
    {
        world = context.Api.World;
        int Block(string code) => world.GetBlock(new AssetLocation(code))?.Id
            ?? throw new InvalidOperationException($"Missing Losting block {code}.");
        soil = Block("game:soil-low-none");
        rock = Block("game:rock-basalt");
        wood = Block("retrotale:blackpine-log");
        leaves = Block("retrotale:blackpine-leaves");
        weed = Block("retrotale:devrons-weed");
        deck = new[] { "nw", "ne", "sw", "se" }.Select(part => Block(DynamicPlatform.CodeFor(part).ToString())).ToArray();
    }

    private int Surface(int x, int z) => Township.Floor + (x * x + z * z < 100 ? 0 :
        (int)Math.Round(2 * Math.Sin(x / 12d + seed % 17) * Math.Cos(z / 15d)));

    public void GenerateColumn(IWorldgenChunkContext context)
    {
        int startX = context.ChunkX * 32, startZ = context.ChunkZ * 32;
        var pos = new BlockPos(0, 0, 0, context.DimensionId);
        var random = new LCGRandom(seed);
        random.InitPositionSeed(startX, startZ);
        for (int x = 0; x < 32; x++)
        for (int z = 0; z < 32; z++)
        {
            pos.X = startX + x;
            pos.Z = startZ + z;
            int dx = pos.X - Township.X, dz = pos.Z - Township.Z;
            int top = Surface(dx, dz);
            for (pos.Y = Township.Floor - 6; pos.Y < top; pos.Y++) context.BlockAccessor.SetBlock(rock, pos);
            context.BlockAccessor.SetBlock(soil, pos);
            // The dark sky controls presentation. A solid roof also blocks sunlight in the light map.
            pos.Y = Township.Floor + 46;
            context.BlockAccessor.SetBlock(rock, pos);
            if (dx is 0 or 1 && dz is 0 or 1)
            {
                pos.Y = top + 1;
                context.BlockAccessor.SetBlock(deck[dx + dz * 2], pos);
            }
            else if (dx * dx + dz * dz > 144 && random.NextInt(18) == 0)
            {
                pos.Y = top + 1;
                context.BlockAccessor.SetBlock(weed, pos);
            }
        }

        for (int x = 4; x < 32; x += 8)
        for (int z = 4; z < 32; z += 8)
        {
            int dx = startX + x - Township.X, dz = startZ + z - Township.Z;
            if (dx * dx + dz * dz < 144 || random.NextInt(5) == 0) continue;
            var root = new BlockPos(startX + x, Surface(dx, dz) + 1, startZ + z, context.DimensionId);
            foreach (var (at, trunk) in BlackPine.Tree(root, 28 + random.NextInt(9)))
                context.BlockAccessor.SetBlock(trunk ? wood : leaves, at);
        }
    }

    internal void SpawnEncounters(int dimension)
    {
        var type = world.GetEntityType(new AssetLocation("retrotale:kuleyda"))
            ?? throw new InvalidOperationException("Missing adult Kuleyda.");
        var slime = world.GetEntityType(new AssetLocation("retrotale:oozek"))
            ?? throw new InvalidOperationException("Missing Oozek.");
        for (int x = -48; x <= 48; x += 24)
        for (int z = -48; z <= 48; z += 24)
        {
            if (x == 0 && z == 0) continue;
            var entity = world.ClassRegistry.CreateEntity(type);
            entity.Pos.SetPos(Township.X + x + .5, Surface(x, z) + 1.02, Township.Z + z + .5);
            entity.Pos.Dimension = dimension;
            world.SpawnEntity(entity);
            var oozek = world.ClassRegistry.CreateEntity(slime);
            oozek.Pos.SetPos(Township.X + x + 3.5, Surface(x + 3, z) + 1.02, Township.Z + z + .5);
            oozek.Pos.Dimension = dimension;
            world.SpawnEntity(oozek);
        }
        void Place(string code, int x, int z, int lift = 0)
        {
            var kind = world.GetEntityType(new AssetLocation(code)) ?? throw new InvalidOperationException($"Missing {code}.");
            DiscSpawns.Spawn(world, kind, new BlockPos(Township.X + x, Surface(x, z) + 1 + lift, Township.Z + z, dimension));
        }
        // Halfway between the trees, which stand every 8 blocks.
        Place("retrotale:ponder", 40, -32);
        Place("retrotale:ponder", -40, 32);
        for (int i = 0; i < 4; i++) Place("retrotale:giantbat", i < 2 ? 32 : -32, i % 2 == 0 ? 24 : -24, 5);
    }
}

public sealed class BlackPine : BlockEntity
{
    private double ready;

    public override void Initialize(ICoreAPI api)
    {
        base.Initialize(api);
        if (api.Side != EnumAppSide.Server) return;
        if (ready == 0)
        {
            ready = api.World.Calendar.TotalHours + 96;
            MarkDirty();
        }
        RegisterGameTickListener(Grow, 30000);
    }

    internal static IEnumerable<(BlockPos At, bool Trunk)> Tree(BlockPos root, int height)
    {
        for (int y = 0; y < height; y++)
        {
            yield return (root.AddCopy(0, y, 0), true);
            if (y < height / 3) continue;
            int radius = Math.Min(3, (height - y) / 4 + 1);
            if (y % 3 == 0) radius--;
            for (int x = -radius; x <= radius; x++)
            for (int z = -radius; z <= radius; z++)
                if ((x != 0 || z != 0) && x * x + z * z <= radius * radius + 1)
                    yield return (root.AddCopy(x, y, z), false);
        }
        yield return (root.AddCopy(0, height, 0), false);
    }

    private void Grow(float dt)
    {
        var world = Api.World;
        var blocks = world.BlockAccessor;
        if (world.Calendar.TotalHours < ready || blocks.GetBlock(Pos.DownCopy()).BlockMaterial != EnumBlockMaterial.Soil ||
            blocks.GetLightLevel(Pos, EnumLightLevelType.MaxLight) != 0 ||
            (Pos.dimension == 0 && blocks.GetRainMapHeightAt(Pos.X, Pos.Z) <= Pos.Y)) return;
        var tree = Tree(Pos, 32).ToArray();
        foreach (var (at, _) in tree)
        {
            if (!blocks.IsValidPos(at) || blocks.GetChunkAtBlockPos(at) == null ||
                (!at.Equals(Pos) && blocks.GetBlock(at).Id != 0) ||
                blocks.GetBlock(at, BlockLayersAccess.Fluid).Id != 0 ||
                blocks.GetLightLevel(at, EnumLightLevelType.MaxLight) != 0) return;
        }
        if (world.GetBlock(new AssetLocation("retrotale:blackpine-log")) is not { } log ||
            world.GetBlock(new AssetLocation("retrotale:blackpine-leaves")) is not { } leaves) return;
        foreach (var (at, trunk) in tree.Reverse()) blocks.SetBlock(trunk ? log.Id : leaves.Id, at);
    }

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        tree.SetDouble("ready", ready);
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor world)
    {
        base.FromTreeAttributes(tree, world);
        ready = tree.GetDouble("ready");
    }
}

public sealed class DevronsWeed : Block
{
    public override void OnEntityInside(IWorldAccessor world, Entity entity, BlockPos pos)
    {
        if (world.Side != EnumAppSide.Server || !entity.Alive || !entity.OnGround ||
            !entity.Pos.AsBlockPos.Equals(pos) || entity.Pos.Motion.X * entity.Pos.Motion.X +
            entity.Pos.Motion.Z * entity.Pos.Motion.Z > .0001) return;
        if (entity is EntityAgent agent && (agent.Controls.Forward || agent.Controls.Backward ||
            agent.Controls.Left || agent.Controls.Right)) return;
        const string key = "retrotale-weed-damage";
        long now = world.ElapsedMilliseconds;
        if (entity.Attributes.GetLong(key) > now) return;
        entity.Attributes.SetLong(key, now + 1000);
        entity.ReceiveDamage(new DamageSource { Source = EnumDamageSource.Block, Type = EnumDamageType.PiercingAttack }, 1);
    }
}
