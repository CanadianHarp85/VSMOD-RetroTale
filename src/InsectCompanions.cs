using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.Essentials;

namespace RetroTale;

public sealed class InsectCompanions : ModSystem
{
    private static readonly AssetLocation Felmite = new("retrotale:felmite");
    private static readonly AssetLocation Lankbug = new("retrotale:lankbug");
    private static readonly AssetLocation Baby = new("retrotale:lankbug-baby");
    private const string CompanionsKey = "retrotale-kuleyda-companions";

    public override void Start(ICoreAPI api) => api.RegisterEntity("RetroTaleFelmite", typeof(EntityFelmite));

    public override void StartServerSide(ICoreServerAPI api) =>
        api.Event.RegisterGameTickListener(_ => SpawnCompanions(api.World), 6000);

    private static void SpawnCompanions(IServerWorldAccessor world)
    {
        foreach (var player in world.AllOnlinePlayers)
        {
            if (player.Entity is not { Alive: true } viewer ||
                player.WorldData.CurrentGameMode == EnumGameMode.Spectator) continue;
            var hosts = world.GetEntitiesAround(viewer.Pos.XYZ, 42, 14, e =>
                e is EntityKuleyda && e.Alive && e.Pos.Dimension == viewer.Pos.Dimension &&
                !e.WatchedAttributes.GetBool(CompanionsKey) && e.Pos.SquareDistanceTo(viewer.Pos) > 36);
            foreach (var host in hosts)
            {
                var sites = FindSites(world, host.Pos.AsBlockPos);
                if (sites.Count < 5) continue;
                var adultSite = sites.Skip(4).FirstOrDefault(site => CanFit(world, Lankbug, site));
                if (adultSite == null) continue;

                int pack = world.Rand.Next(3, 5);
                for (int i = 0; i < pack; i++) Spawn(world, Felmite, sites[i]);
                Spawn(world, Lankbug, adultSite);
                var babySite = sites.Skip(4).FirstOrDefault(site => !site.Equals(adultSite) && CanFit(world, Baby, site));
                if (babySite != null && world.Rand.Next(3) == 0) Spawn(world, Baby, babySite);
                host.WatchedAttributes.SetBool(CompanionsKey, true);
            }
        }
    }

    private static List<BlockPos> FindSites(IServerWorldAccessor world, BlockPos origin)
    {
        var blocks = world.BlockAccessor;
        var sites = new List<BlockPos>();
        for (int attempt = 0; attempt < 40 && sites.Count < 6; attempt++)
        {
            var site = origin.AddCopy(world.Rand.Next(-7, 8), world.Rand.Next(-3, 4), world.Rand.Next(-7, 8));
            if (!blocks.IsValidPos(site.UpCopy()) || !blocks.IsValidPos(site.DownCopy()) ||
                blocks.GetChunkAtBlockPos(site) == null || sites.Any(other => other.Equals(site)) ||
                !blocks.GetBlock(site.DownCopy()).SideSolid[BlockFacing.UP.Index] ||
                blocks.GetBlock(site).Id != 0 || blocks.GetBlock(site.UpCopy()).Id != 0 ||
                blocks.GetBlock(site, BlockLayersAccess.Fluid).Id != 0) continue;
            sites.Add(site);
        }
        return sites;
    }

    private static bool CanFit(IServerWorldAccessor world, AssetLocation code, BlockPos site)
    {
        if (world.GetEntityType(code) is not { } type) return false;
        var box = new Cuboidf(-type.CollisionBoxSize.X / 2, 0, -type.CollisionBoxSize.X / 2,
            type.CollisionBoxSize.X / 2, type.CollisionBoxSize.Y, type.CollisionBoxSize.X / 2);
        return !world.CollisionTester.IsColliding(world.BlockAccessor, box,
            new Vec3d(site.X + .5, site.InternalY + .04, site.Z + .5), false);
    }

    private static void Spawn(IServerWorldAccessor world, AssetLocation code, BlockPos site)
    {
        if (world.GetEntityType(code) is not { } type) return;
        var creature = world.ClassRegistry.CreateEntity(type);
        creature.Pos.SetPosWithDimension(new Vec3d(site.X + .5, site.InternalY + .04, site.Z + .5));
        world.SpawnEntity(creature);
    }
}

public sealed class EntityFelmite : EntityAgent
{
    private LankbugHunt? hunt;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side == EnumAppSide.Server && Alive)
            (hunt ??= new LankbugHunt(this, 2, .036f)).Update(dt, true);
    }

    public override void OnEntityDespawn(EntityDespawnData despawn)
    {
        hunt?.Stop();
        base.OnEntityDespawn(despawn);
    }
}

internal sealed class LankbugHunt(EntityAgent hunter, float damage, float speed)
{
    private WaypointsTraverser? path;
    private float untilCheck;
    private float cooldown;

    internal void Update(float dt, bool enabled)
    {
        if (!enabled) { Stop(); return; }
        path?.OnGameTick(dt);
        untilCheck -= dt;
        cooldown -= dt;
        if (untilCheck > 0) return;
        untilCheck = .65f;

        if (hunter.World.AllOnlinePlayers.Any(p => p.WorldData.CurrentGameMode == EnumGameMode.Survival &&
            p.Entity is { Alive: true } && p.Entity.Pos.Dimension == hunter.Pos.Dimension &&
            p.Entity.Pos.SquareDistanceTo(hunter.Pos) < 16 * 16))
        {
            Stop();
            return;
        }

        var prey = hunter.World.GetEntitiesAround(hunter.Pos.XYZ, 12, 4, e => e.Alive &&
            e.Pos.Dimension == hunter.Pos.Dimension && e.Code is { Domain: "retrotale", Path: "lankbug" or "lankbug-baby" })
            .MinBy(e => e.Pos.SquareDistanceTo(hunter.Pos));
        if (prey == null) { Stop(); return; }

        if (prey.Pos.SquareDistanceTo(hunter.Pos) < 2.8 && ResoluteGuardians.ClearLine(hunter, prey))
        {
            Stop();
            if (cooldown > 0) return;
            cooldown = 1.3f;
            prey.ReceiveDamage(new DamageSource
            {
                Source = EnumDamageSource.Entity, SourceEntity = hunter, Type = EnumDamageType.PiercingAttack
            }, damage);
            return;
        }

        if (path != null) return;
        hunter.GetBehavior<Vintagestory.GameContent.EntityBehaviorTaskAI>()?.TaskManager.StopTasks();
        path = new WaypointsTraverser(hunter, EnumAICreatureType.LandCreature);
        if (!path.NavigateTo_Async(prey.Pos.XYZ.Clone(), speed, 1.15f, Stop, Stop, Stop, 500)) Stop();
    }

    internal void Stop()
    {
        var previous = path;
        path = null;
        previous?.Stop();
    }
}
