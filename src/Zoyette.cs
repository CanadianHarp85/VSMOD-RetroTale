using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.Essentials;
using Vintagestory.GameContent;

namespace RetroTale;

public sealed class Zoyettes : ModSystem
{
    internal static readonly AssetLocation Code = new("retrotale:zoyette");

    public override void Start(ICoreAPI api) => api.RegisterEntity("RetroTaleZoyette", typeof(EntityZoyette));

    public override void StartServerSide(ICoreServerAPI api)
    {
        EntityZoyette.AnimalTag = api.EntityTagRegistry.CreateTagSet((IEnumerable<string>)["animal"]);
        api.Event.RegisterGameTickListener(_ => Spawn(api), 60000);
    }

    private static void Spawn(ICoreServerAPI api)
    {
        var world = api.World;
        var blocks = world.BlockAccessor;
        var retro = api.ModLoader.GetModSystem<RetroSystem>();
        if (world.GetEntityType(Code) is not { } type) return;

        foreach (var player in world.AllOnlinePlayers)
        {
            if (player.Entity is not { Alive: true } viewer ||
                player.WorldData.CurrentGameMode == EnumGameMode.Spectator) continue;
            var origin = viewer.Pos.AsBlockPos;
            bool haunted = retro.IsHauntedDimension(origin.dimension);
            if ((!haunted && origin.dimension != 0) || world.Rand.Next(haunted ? 3 : 25) != 0 ||
                world.GetEntitiesAround(viewer.Pos.XYZ, 64, 24,
                    e => e.Alive && e.Pos.Dimension == origin.dimension && e.Code == Code).Length > 0) continue;

            BlockPos? redwood = haunted ? null : FindRedwood(world, origin);
            if (!haunted && redwood == null) continue;
            for (int i = 0; i < 24; i++)
            {
                var site = origin.AddCopy(world.Rand.Next(-25, 26), world.Rand.Next(-5, 6), world.Rand.Next(-25, 26));
                if (origin.DistanceSqTo(site.X, site.Y, site.Z) < 121 ||
                    redwood?.DistanceSqTo(site.X, site.Y, site.Z) > 2500 ||
                    !blocks.IsValidPos(site.UpCopy(2)) || !blocks.IsValidPos(site.DownCopy()) ||
                    blocks.GetChunkAtBlockPos(site) == null ||
                    !blocks.GetBlock(site.DownCopy()).SideSolid[BlockFacing.UP.Index] ||
                    blocks.GetBlock(site, BlockLayersAccess.Fluid).Id != 0) continue;

                var feet = new Vec3d(site.X + .5, site.InternalY + .04, site.Z + .5);
                if (world.CollisionTester.IsColliding(blocks, new Cuboidf(-.7f, 0, -.7f, .7f, 1.9f, .7f), feet, false))
                    continue;
                var zoyette = world.ClassRegistry.CreateEntity(type);
                zoyette.Pos.SetPosWithDimension(feet);
                world.SpawnEntity(zoyette);
                break;
            }
        }
    }

    private static BlockPos? FindRedwood(IServerWorldAccessor world, BlockPos origin)
    {
        var blocks = world.BlockAccessor;
        // Redwood trunks are broad. An evenly spaced grid keeps the habitat scan local and bounded.
        for (int x = -46; x <= 46; x += 2)
        for (int z = -46; z <= 46; z += 2)
        {
            if (x * x + z * z > 2304) continue;
            var at = origin.AddCopy(x, 0, z);
            if (!blocks.IsValidPos(at) || blocks.GetChunkAtBlockPos(at) == null) continue;
            for (int y = -5; y <= 10; y++)
            {
                at.Y = origin.Y + y;
                if (!blocks.IsValidPos(at)) continue;
                string? code = blocks.GetBlock(at).Code?.Path;
                if (code?.StartsWith("log-", StringComparison.Ordinal) == true &&
                    code.Contains("-redwood-", StringComparison.Ordinal)) return at;
            }
        }
        return null;
    }
}

public sealed class EntityZoyette : EntityAgent
{
    private enum Stance { Watching, Hunting, Charging, Retreating, Waiting, Committed, Eating }
    private const float ChargeSpeed = .062f;
    internal static TagSetFast AnimalTag;
    private static readonly string[] Game = ["goat-", "hare-", "chicken-", "pig-"];
    private WaypointsTraverser? walker;
    private Stance stance;
    private Entity? target;
    private Vec3d? retreatFrom;
    private float reconsider;
    private float nextChargeRoll = 60;
    private float nextBite;
    private float nextPath;
    private float taken;
    private float dealt;
    private float wait;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server || !Alive) return;
        walker ??= new WaypointsTraverser(this, EnumAICreatureType.LandCreature);
        walker.OnGameTick(dt);
        nextChargeRoll -= dt;
        nextBite -= dt;
        nextPath -= dt;
        wait -= dt;
        reconsider -= dt;
        if (reconsider > 0) return;
        reconsider = .12f;

        if (target != null && (target.Pos.Dimension != Pos.Dimension || target.Pos.SquareDistanceTo(Pos) > 42 * 42 ||
            !target.Alive && stance != Stance.Eating || target is EntityPlayer p && !ValidPlayer(p)))
            SetStance(Stance.Watching);

        switch (stance)
        {
            case Stance.Retreating:
            case Stance.Waiting:
                WatchRetreat();
                return;
            case Stance.Eating:
                if (wait <= 0)
                {
                    if (target is { Alive: false } carcass && carcass.Pos.SquareDistanceTo(Pos) < 9 &&
                        World.GetEntityById(carcass.EntityId) == carcass && World is IServerWorldAccessor server)
                        server.DespawnEntity(carcass, new EntityDespawnData { Reason = EnumDespawnReason.Removed });
                    SetStance(Stance.Watching);
                }
                return;
            case Stance.Charging:
            case Stance.Committed:
            case Stance.Hunting:
                if (target != null) Chase();
                return;
        }

        var player = World.AllOnlinePlayers.Where(p => p.Entity is { Alive: true } && ValidPlayer(p.Entity) &&
            p.Entity.Pos.SquareDistanceTo(Pos) < 18 * 18).MinBy(p => p.Entity.Pos.SquareDistanceTo(Pos))?.Entity;
        if (player != null)
        {
            if (nextChargeRoll <= 0)
            {
                nextChargeRoll = 60;
                if (World.Rand.Next(20) == 0)
                {
                    taken = dealt = 0;
                    SetStance(Stance.Charging, player);
                    return;
                }
            }

            Face(player.Pos.XYZ);
            if (player.Pos.SquareDistanceTo(Pos) < 5 * 5 && walker.Ready)
                WalkAway(player.Pos.XYZ, 4, .031f, StopMoving);
            return;
        }

        var animal = World.GetNearestEntity(Pos.XYZ, 16, 5, e =>
            e.Alive && e.Pos.Dimension == Pos.Dimension && e.Properties.Tags.Overlaps(AnimalTag) && e.Code?.Domain == "game" &&
            (Game.Any(prefix => e.Code.Path.StartsWith(prefix, StringComparison.Ordinal)) ||
             e.Code.Path.StartsWith("wolf-", StringComparison.Ordinal) || e.Code.Path.StartsWith("bear-", StringComparison.Ordinal)));
        if (animal != null) SetStance(Stance.Hunting, animal);
    }

    public override bool ReceiveDamage(DamageSource source, float damage)
    {
        var hp = GetBehavior<EntityBehaviorHealth>();
        float before = hp?.Health ?? 0;
        bool applied = base.ReceiveDamage(source, damage);
        if (!applied || !Alive || World.Side != EnumAppSide.Server || source.Type == EnumDamageType.Heal ||
            source.GetCauseEntity() is not { } attacker || hp == null || hp.Health >= before) return applied;

        if (attacker is EntityPlayer player && ValidPlayer(player))
        {
            if (stance is Stance.Retreating or Stance.Waiting)
            {
                SetStance(Stance.Committed, player);
                return applied;
            }
            if (stance != Stance.Committed && (stance != Stance.Charging || attacker != target))
            {
                taken = dealt = 0;
                SetStance(Stance.Charging, player);
            }
            if (stance == Stance.Charging)
            {
                taken += before - hp.Health;
                if (taken >= 10) Retreat();
            }
        }
        else if (attacker.Properties.Tags.Overlaps(AnimalTag) && stance is Stance.Watching or Stance.Hunting or Stance.Eating)
        {
            SetStance(Stance.Hunting, attacker);
        }
        return applied;
    }

    private bool ValidPlayer(EntityPlayer player) => player.Pos.Dimension == Pos.Dimension &&
        player.Player?.WorldData.CurrentGameMode == EnumGameMode.Survival;

    private void Chase()
    {
        var prey = target!;
        if (prey.Pos.SquareDistanceTo(Pos) > 2.2 * 2.2 || !ResoluteGuardians.ClearLine(this, prey))
        {
            if (walker!.Ready && nextPath <= 0)
            {
                nextPath = .45f;
                if (walker.NavigateTo_Async(prey.Pos.XYZ.Clone(), ChargeSpeed, 1.65f, StopMoving, StopMoving, StopMoving, 650))
                    AnimManager.StartAnimation("run");
            }
            return;
        }

        StopMoving();
        Face(prey.Pos.XYZ);
        if (nextBite > 0) return;
        nextBite = .30f;
        AnimManager.StartAnimation("bite");
        var hp = prey.GetBehavior<EntityBehaviorHealth>();
        float before = hp?.Health ?? 0;
        prey.ReceiveDamage(new DamageSource
        {
            Source = EnumDamageSource.Entity, SourceEntity = this, Type = EnumDamageType.PiercingAttack
        }, prey.Properties.Tags.Overlaps(AnimalTag) ? 1 : .5f);
        if (stance == Stance.Charging && hp != null)
        {
            dealt += Math.Max(0, before - hp.Health);
            if (dealt >= 15) Retreat();
        }
        if (!prey.Alive && prey.Code?.Domain == "game" &&
            Game.Any(prefix => prey.Code.Path.StartsWith(prefix, StringComparison.Ordinal)))
        {
            SetStance(Stance.Eating, prey);
            wait = 6;
            AnimManager.StartAnimation("eat");
        }
    }

    private void Retreat()
    {
        if (target == null) return;
        var player = target;
        retreatFrom = player.Pos.XYZ.Clone();
        SetStance(Stance.Retreating, player);
        wait = 8;
        WalkAway(retreatFrom, 12, ChargeSpeed, () => SetStance(Stance.Waiting, player));
    }

    private void WatchRetreat()
    {
        var player = target;
        if (player == null) return;
        if (retreatFrom != null && player.Pos.XYZ.SquareDistanceTo(retreatFrom) > 9 &&
            player.Pos.SquareDistanceTo(Pos) < 7 * 7)
        {
            SetStance(Stance.Committed, player);
            return;
        }
        if (stance == Stance.Retreating && wait <= 0) SetStance(Stance.Waiting, player);
        if (stance == Stance.Waiting) Face(player.Pos.XYZ);
    }

    private void WalkAway(Vec3d from, double distance, float speed, Action done)
    {
        if (walker == null) { done(); return; }
        double heading = Math.Atan2(Pos.Z - from.Z, Pos.X - from.X);
        foreach (double offset in new[] { 0d, .65, -.65, 1.25, -1.25 })
        {
            var destination = Pos.AsBlockPos.AddCopy((int)Math.Round(distance * Math.Cos(heading + offset)), 0,
                (int)Math.Round(distance * Math.Sin(heading + offset)));
            if (!World.BlockAccessor.IsValidPos(destination) || World.BlockAccessor.GetChunkAtBlockPos(destination) == null)
                continue;
            var at = new Vec3d(destination.X + .5, destination.InternalY, destination.Z + .5);
            if (walker.NavigateTo_Async(at, speed, .85f, done, done, done, 850))
            {
                AnimManager.StartAnimation("run");
                return;
            }
        }
        done();
    }

    private void Face(Vec3d point) => Pos.Yaw = (float)Math.Atan2(Pos.X - point.X, Pos.Z - point.Z);

    private void StopMoving()
    {
        walker?.Stop();
        AnimManager.StopAnimation("run");
    }

    private void SetStance(Stance next, Entity? subject = null)
    {
        StopMoving();
        if (stance == Stance.Eating) AnimManager.StopAnimation("eat");
        stance = next;
        target = subject;
    }

    public override void OnEntityDespawn(EntityDespawnData despawn)
    {
        StopMoving();
        base.OnEntityDespawn(despawn);
    }
}
