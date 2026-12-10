using RetroTale.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace RetroTale;

public sealed class EntityWitness : EntityAgent
{
    internal static readonly AssetLocation Screech = new("game:sounds/creature/shiver/shock");
    private float elapsed;
    private float attackCooldown;
    public override bool ApplyGravity => false;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (!Alive || World.Side != EnumAppSide.Server) return;
        elapsed += dt;
        attackCooldown -= dt;
        if (elapsed < .2f) return;
        elapsed = 0;
        var target = World.GetNearestEntity(Pos.XYZ, 12, 7, entity => entity.Alive &&
            entity.Pos.Dimension == Pos.Dimension && (entity is EntityPlayer || entity.Code.Path == "tamper"));
        if (target == null) return;
        double dx = target.Pos.X - Pos.X, dz = target.Pos.Z - Pos.Z;
        double dy = target.Pos.Y + (target is EntityPlayer ? 1.6 : .6) - Pos.Y;
        double squared = dx * dx + dz * dz;
        double distance = Math.Sqrt(squared + dy * dy);
        var path = Pos.AsBlockPos.AddCopy(Math.Sign(dx), Math.Sign(dy), Math.Sign(dz));
        if (distance > 4 && World.BlockAccessor.GetBlock(path).CollisionBoxes is not { Length: > 0 })
            Pos.Motion.Set(dx / distance * .022, Math.Clamp(dy * .035, -.025, .025), dz / distance * .022);
        else Pos.Motion.Set(0, 0, 0);
        Pos.Yaw = (float)Math.Atan2(dx, dz);
        if (distance > 6 || distance < 1 || attackCooldown > 0 || !ClearBeam(target)) return;
        attackCooldown = target is EntityPlayer ? 8 : 24;
        target.Pos.Motion.Add(-dx / distance * .11, .035, -dz / distance * .11);
        World.PlaySoundAt(Screech, this, null, false, 20, .55f);
        target.ReceiveDamage(new DamageSource { Source = EnumDamageSource.Entity, SourceEntity = this,
            Type = EnumDamageType.BluntAttack }, 2);
    }

    private bool ClearBeam(Entity target)
    {
        var start = Pos.AsBlockPos;
        var end = target.Pos.AsBlockPos.UpCopy();
        int steps = Math.Max(Math.Max(Math.Abs(start.X - end.X), Math.Abs(start.Z - end.Z)), Math.Abs(start.Y - end.Y));
        for (int i = 1; i < steps; i++)
        {
            var current = start.AddCopy((end.X - start.X) * i / steps, (end.Y - start.Y) * i / steps,
                (end.Z - start.Z) * i / steps);
            if (World.BlockAccessor.GetBlock(current).SideSolid.All) return false;
        }
        return true;
    }
}

internal sealed class VoidEncounters(ICoreServerAPI api, System.Func<int, DestinationDefinition?> destinationFor)
{
    private readonly Dictionary<string, EntityProperties> species = new(StringComparer.Ordinal);
    private readonly VoidRifts rifts = new(api, destinationFor);

    internal void Start()
    {
        foreach (string name in new[] { "witness", "tamper", "thieflet", "heist", "crumb", "crumb-gloop" })
            species[name] = api.World.GetEntityType(new AssetLocation("retrotale", name))
                ?? throw new InvalidOperationException($"Missing Void creature {name}.");
        api.Event.RegisterGameTickListener(Tick, 12000);
        rifts.Start();
    }

    private void Tick(float dt)
    {
        var world = api.World;
        foreach (var party in world.AllOnlinePlayers.Where(p => p.Entity is { Alive: true })
            .GroupBy(p => p.Entity.Pos.Dimension))
        {
            var home = destinationFor(party.Key);
            var anchor = party.First().Entity.Pos;
            if (home?.Id == "nihlium") rifts.Tick(anchor, unevenTerrain: true);
            if (home?.Kind != "void") continue;
            foreach (var player in party) PhantomActivity(player.Entity);
            var loaded = world.LoadedEntities.Values.Where(e => e.Alive && e.Pos.Dimension == party.Key &&
                e.Code.Domain == "retrotale").ToLookup(e => e.Code.Path);
            if (home.Id == "voidspires") rifts.Tick(anchor);
            if (loaded["witness"].Count() < 3) SpawnNear("witness", anchor, 1, party);
            if (home.Id != "void-monarchium" && loaded["tamper"].Count() < 6)
                SpawnNear("tamper", anchor, Math.Min(6 - loaded["tamper"].Count(), world.Rand.Next(1, 4)), party);
        }
    }

    internal void ClearRifts(int dimension) => rifts.Clear(dimension);
    internal void Dispose() => rifts.Dispose();

    private void PhantomActivity(EntityPlayer player)
    {
        double stability = player.GetBehavior<EntityBehaviorTemporalStabilityAffected>()?.OwnStability ?? 1;
        if (stability >= .6 || api.World.Rand.NextDouble() >= .65 - stability) return;
        var pos = player.Pos;
        double angle = api.World.Rand.NextDouble() * Math.Tau;
        var sound = api.World.Rand.Next(2) == 0 ? EntityWitness.Screech : new AssetLocation("game:sounds/creature/drifter-aggro1");
        api.World.PlaySoundAt(sound, pos.X + Math.Cos(angle) * 6, pos.InternalY + 1,
            pos.Z + Math.Sin(angle) * 6, null, false, 14, .65f);
        if (stability < .2 && api.World.Rand.Next(4) == 0)
            player.ReceiveDamage(new DamageSource { Source = EnumDamageSource.Internal,
                Type = EnumDamageType.BluntAttack }, 1);
    }

    internal void StockHovels(VoidPocket pocket, int dimension)
    {
        foreach (var (x, z, count) in pocket.ThiefletPacks())
        {
            for (int i = 0; i < count; i++)
            {
                var pos = new BlockPos(Township.X + x - 2 + i % 5, Township.Floor + 1,
                    Township.Z + z - 2 + i / 5, dimension);
                if (Clear(pos, 0)) Spawn("thieflet", pos);
            }
            var center = new BlockPos(Township.X + x, Township.Floor + 1, Township.Z + z, dimension);
            if (pocket.IsMonarchium)
            {
                var corner = center.AddCopy(4, 0, 4);
                if (Clear(corner, 1)) Spawn("crumb", corner);
                continue;
            }
            for (int i = 6; i <= 13; i++)
            {
                double radius = Math.Sqrt(x * x + z * z);
                var outside = center.AddCopy(-(int)Math.Round(i * x / radius), 0, -(int)Math.Round(i * z / radius));
                if (!Clear(outside, 1)) continue;
                if (Spawn("heist", outside) is EntityHeist heist) heist.SetHovel(center);
                break;
            }
        }
    }

    private void SpawnNear(string name, EntityPos anchor, int count, IEnumerable<IPlayer> party)
    {
        var rand = api.World.Rand;
        for (int attempt = 0; attempt < 18; attempt++)
        {
            double angle = rand.NextDouble() * Math.Tau;
            int radius = rand.Next(10, 22);
            var pos = new BlockPos((int)Math.Floor(anchor.X + Math.Cos(angle) * radius),
                Township.Floor + 1, (int)Math.Floor(anchor.Z + Math.Sin(angle) * radius), anchor.Dimension);
            if (party.Any(player => player.Entity.Pos.XYZ.SquareDistanceTo(pos.X + .5, pos.InternalY, pos.Z + .5) < 64) ||
                !Clear(pos, name == "witness" ? 2 : 0)) continue;
            if (name == "witness") pos.Y++;
            Spawn(name, pos);
            for (int n = 1; n < count; n++)
            {
                var next = pos.AddCopy(n % 2 == 0 ? n : -n, 0, 1);
                if (Clear(next, 0)) Spawn(name, next);
            }
            return;
        }
    }

    private bool Clear(BlockPos pos, int height)
    {
        var acc = api.World.BlockAccessor;
        if (acc.GetChunkAtBlockPos(pos) == null ||
            !acc.GetBlock(pos.DownCopy()).SideSolid[BlockFacing.UP.Index]) return false;
        for (int y = 0; y <= height; y++)
        {
            var next = pos.AddCopy(0, y, 0);
            if (acc.GetBlock(next).CollisionBoxes is { Length: > 0 } ||
                acc.GetBlock(next, BlockLayersAccess.Fluid).IsLiquid()) return false;
        }
        return true;
    }

    private Entity Spawn(string name, BlockPos pos)
    {
        var entity = api.World.ClassRegistry.CreateEntity(species[name]);
        entity.Pos.SetPos(pos.X + .5, pos.Y + .02, pos.Z + .5);
        entity.Pos.Dimension = pos.dimension;
        entity.Pos.Yaw = (float)(api.World.Rand.NextDouble() * Math.Tau);
        api.World.SpawnEntity(entity);
        return entity;
    }
}
