using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace RetroTale;

public sealed class EntityVoidHole : Entity
{
    private const string ElectricKey = "retrotale-electric";
    private const string ClosedAtKey = "retrotale-voidhole-closes";
    private static readonly AssetLocation[] VoidCreatures =
        ["retrotale:crumb", "retrotale:crumb-gloop", "retrotale:thieflet", "retrotale:tamper", "retrotale:heist", "retrotale:witness"];
    private static readonly AssetLocation[] HauntedCreatures =
        ["rustremover:archfelkoy", "retrotale:ponder", "retrotale:darkseraph", "retrotale:wish", "retrotale:zoyette"];
    internal static readonly AssetLocation CodeId = new("retrotale:voidhole");
    private const string SourceKey = "retrotale-source-voidhole";
    private const float PlayerRange = 48;
    private const int PopulationLimit = 4;
    private float elapsed;

    public override bool ApplyGravity => false;
    public override bool IsInteractable => false;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (!Alive) return;
        elapsed += dt;
        if (World.Side == EnumAppSide.Client)
        {
            if (elapsed < .09f) return;
            elapsed = 0;
            RenderColor = WatchedAttributes.GetBool(ElectricKey)
                ? ColorUtil.ToRgba(255, 78, 80, 135)
                : ColorUtil.ToRgba(255, 30, 23, 30);
            ShedParticles();
            return;
        }

        if (!WatchedAttributes.HasAttribute(ClosedAtKey))
        {
            WatchedAttributes.SetBool(ElectricKey, World.Rand.Next(20) == 0);
            WatchedAttributes.SetDouble(ClosedAtKey, World.Calendar.TotalHours + 24);
        }
        if (World.Calendar.TotalHours >= WatchedAttributes.GetDouble(ClosedAtKey))
        {
            Die(EnumDespawnReason.Expire);
            return;
        }
        if (elapsed < 45) return;
        elapsed = 0;

        if (!World.AllOnlinePlayers.Any(player => player.Entity is { Alive: true, Teleporting: false } visitor &&
            player.WorldData.CurrentGameMode != EnumGameMode.Spectator && visitor.Pos.Dimension == Pos.Dimension &&
            visitor.Pos.SquareDistanceTo(Pos) <= PlayerRange * PlayerRange)) return;
        if (CountReleasedNearby() >= PopulationLimit) return;

        var pool = WatchedAttributes.GetBool(ElectricKey) ? HauntedCreatures : VoidCreatures;
        var arrival = Pos.XYZ.AddCopy(0, 1, 0);
        var available = pool.Select(World.GetEntityType).Where(type => type != null &&
            Fits(World, arrival, type.CollisionBoxSize.X, type.CollisionBoxSize.Y)).ToArray();
        if (available.Length == 0) return;

        var creature = World.ClassRegistry.CreateEntity(available[World.Rand.Next(available.Length)]);
        creature.Pos.SetPosWithDimension(arrival);
        creature.Attributes.SetLong(SourceKey, EntityId);
        World.SpawnEntity(creature);
    }

    internal int CountReleasedNearby() => World.GetEntitiesAround(Pos.XYZ, PlayerRange, PlayerRange, entity =>
        entity.Alive && entity.Pos.Dimension == Pos.Dimension &&
        entity.Attributes.GetLong(SourceKey, -1) == EntityId &&
        entity.Pos.SquareDistanceTo(Pos) <= PlayerRange * PlayerRange).Length;

    internal static bool Fits(IWorldAccessor world, Vec3d arrival, float width, float height)
    {
        var site = new BlockPos(0).SetAndCorrectDimension(arrival);
        var blocks = world.BlockAccessor;
        if (!blocks.IsValidPos(site.UpCopy((int)Math.Ceiling(height))) ||
            blocks.GetChunkAtBlockPos(site) == null || blocks.GetBlock(site, BlockLayersAccess.Fluid).Id != 0) return false;

        float half = width / 2;
        return !world.CollisionTester.IsColliding(blocks,
            new Cuboidf(-half, 0, -half, half, height, half), arrival, false);
    }

    internal static EntityVoidHole? Open(IServerWorldAccessor world, Vec3d position, float yaw)
    {
        if (world.GetEntityType(CodeId) is not { } type) return null;
        var hole = (EntityVoidHole)world.ClassRegistry.CreateEntity(type);
        hole.Pos.SetPosWithDimension(position);
        hole.Pos.Yaw = yaw;
        world.SpawnEntity(hole);
        return hole;
    }

    private void ShedParticles()
    {
        var rng = World.Rand;
        bool electric = WatchedAttributes.GetBool(ElectricKey);
        for (int i = 0; i < 4; i++)
        {
            double t = rng.NextDouble() * 2 - 1;
            var at = Pos.XYZ.AddCopy(.5 * t * Math.Cos(Pos.Yaw), 1.6 + 1.4 * t, -.5 * t * Math.Sin(Pos.Yaw));
            int tint = electric && rng.Next(4) == 0
                ? ColorUtil.ToRgba(235, 151, 161, 255)
                : ColorUtil.ToRgba(225, 18, 12, 25);
            World.SpawnParticles(new SimpleParticleProperties(1, 2, tint, at, at,
                new Vec3f(-.16f, -.1f, -.16f), new Vec3f(.16f, .23f, .16f),
                .6f, 0f, .12f, .45f, EnumParticleModel.Quad));
        }
    }
}

public sealed class VoidHoleSpawns : ModSystem
{
    public override void StartServerSide(ICoreServerAPI api) =>
        api.Event.RegisterGameTickListener(_ => TrySpawn(api), 60000);

    private static void TrySpawn(ICoreServerAPI api)
    {
        var world = api.World;
        if (world.Config.GetString("temporalRifts", "visible") == "off") return;
        var retro = api.ModLoader.GetModSystem<RetroSystem>();
        var blocks = world.BlockAccessor;
        foreach (var player in world.AllOnlinePlayers)
        {
            if (player.Entity is not { Alive: true, Teleporting: false } visitor ||
                player.WorldData.CurrentGameMode == EnumGameMode.Spectator ||
                !retro.IsVoidDimension(visitor.Pos.Dimension) || world.Rand.Next(5) != 0 ||
                world.GetEntitiesAround(visitor.Pos.XYZ, 64, 40, e =>
                    e is EntityVoidHole && e.Alive && e.Pos.Dimension == visitor.Pos.Dimension).Length != 0) continue;

            var origin = visitor.Pos.AsBlockPos;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                double angle = world.Rand.NextDouble() * Math.Tau;
                int distance = world.Rand.Next(13, 27);
                var site = origin.AddCopy((int)Math.Round(Math.Cos(angle) * distance), world.Rand.Next(-4, 5),
                    (int)Math.Round(Math.Sin(angle) * distance));
                var floor = site.DownCopy();
                if (PlayerRegionRifts.IsBlocked(api, site)) continue;
                if (!blocks.IsValidPos(floor) || !blocks.GetBlock(floor).SideSolid[BlockFacing.UP.Index]) continue;
                var position = site.ToVec3d().Add(.5, .05, .5);
                if (!EntityVoidHole.Fits(world, position, 1.5f, 3.2f)) continue;
                EntityVoidHole.Open(world, position, (float)angle);
                break;
            }
        }
    }
}
