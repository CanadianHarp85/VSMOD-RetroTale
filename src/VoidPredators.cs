using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.Essentials;

namespace RetroTale;

public sealed class EntityHeist : EntityAgent
{
    private const string Carrier = "retrotale-heist";
    private WaypointsTraverser? walker;
    private Entity? prey;
    private bool carrying;
    private float nextDecision;
    private float timeout;
    private float retry;

    internal void SetHovel(BlockPos hovel)
    {
        WatchedAttributes.SetInt("hovelX", hovel.X);
        WatchedAttributes.SetInt("hovelY", hovel.Y);
        WatchedAttributes.SetInt("hovelZ", hovel.Z);
    }

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server) return;
        if (!Alive) { Release(); return; }
        walker ??= new WaypointsTraverser(this, EnumAICreatureType.LandCreature);
        walker.OnGameTick(dt);
        if (prey != null && (!prey.Alive || (!carrying && prey.Teleporting) || prey.Pos.Dimension != Pos.Dimension ||
            World.GetEntityById(prey.EntityId) != prey)) Release();
        retry -= dt;
        timeout -= dt;
        if (carrying && timeout <= 0) Release();
        nextDecision -= dt;
        if (nextDecision > 0) return;
        nextDecision = .45f;

        if (carrying && prey != null)
        {
            if (FartherThanHovel(2) && prey.Pos.XYZ.SquareDistanceTo(Pos.XYZ) > 36) { Release(); return; }
            if (!FartherThanHovel(2)) { Release(); return; }
            var behind = Pos.Copy();
            behind.X -= Math.Sin(Pos.Yaw) * .8;
            behind.Z -= Math.Cos(Pos.Yaw) * .8;
            prey.TeleportTo(behind, null);
            return;
        }
        if (retry > 0) return;
        prey = World.GetNearestEntity(Pos.XYZ, 16, 4, e => e.Alive && !e.Teleporting && e.Pos.Dimension == Pos.Dimension &&
            (e is EntityPlayer || e.Code == new AssetLocation("retrotale:tamper")) &&
            (World.GetEntityById(e.WatchedAttributes.GetLong(Carrier)) is not EntityHeist heist ||
                heist.prey != e || !heist.carrying));
        if (prey == null) { StopMoving(); return; }
        if (prey.Pos.XYZ.SquareDistanceTo(Pos.XYZ) <= 2.25)
        {
            prey.WatchedAttributes.SetLong(Carrier, EntityId);
            carrying = true;
            timeout = 25;
            var goal = new BlockPos(WatchedAttributes.GetInt("hovelX"), WatchedAttributes.GetInt("hovelY"),
                WatchedAttributes.GetInt("hovelZ"), Pos.Dimension);
            Move(new Vec3d(goal.X + .5, goal.InternalY, goal.Z + .5), .028f, Release);
        }
        else if (walker.Ready)
            Move(prey.Pos.XYZ, .045f, null);
    }

    private bool FartherThanHovel(double radius)
    {
        double dx = Pos.X - WatchedAttributes.GetInt("hovelX") - .5;
        double dz = Pos.Z - WatchedAttributes.GetInt("hovelZ") - .5;
        return dx * dx + dz * dz > radius * radius;
    }

    private void Move(Vec3d goal, float speed, Action? done)
    {
        if (walker!.NavigateTo_Async(goal, speed, 1.25f, done ?? StopMoving, Release, Release, 1200))
            AnimManager.StartAnimation("run");
        else if (carrying) Release();
    }

    private void StopMoving()
    {
        walker?.Stop();
        AnimManager.StopAnimation("run");
    }

    private void Release()
    {
        if (carrying && prey?.WatchedAttributes.GetLong(Carrier) == EntityId)
            prey.WatchedAttributes.RemoveAttribute(Carrier);
        prey = null;
        carrying = false;
        retry = 2;
        StopMoving();
    }

    public override void OnEntityDespawn(EntityDespawnData despawn)
    {
        if (World.Side == EnumAppSide.Server) Release();
        base.OnEntityDespawn(despawn);
    }
}

public sealed class EntityCrumb : EntityAgent
{
    private Entity? attachedTo;
    private float cooldown;
    private float interval;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server || !Alive) { attachedTo = null; return; }
        cooldown -= dt;
        interval -= dt;
        if (interval > 0) return;
        interval = .55f;
        if (attachedTo is { } victim)
        {
            if (!victim.Alive || victim.Teleporting || victim.Pos.Dimension != Pos.Dimension ||
                victim.Pos.XYZ.SquareDistanceTo(Pos.XYZ) > 36 || World.GetEntityById(victim.EntityId) != victim)
            {
                attachedTo = null;
                return;
            }
            Pos.SetPos(victim.Pos.X, victim.Pos.Y + .15, victim.Pos.Z);
            Pos.Motion.Set(0, 0, 0);
            if (cooldown <= 0)
            {
                Hurt(victim, this, 1);
                cooldown = 2;
            }
            return;
        }

        var target = World.GetNearestEntity(Pos.XYZ, 12, 4, entity => entity is EntityPlayer { Alive: true, Teleporting: false } &&
            entity.Pos.Dimension == Pos.Dimension);
        if (target == null) { Pos.Motion.Set(0, 0, 0); return; }
        double dx = target.Pos.X - Pos.X, dz = target.Pos.Z - Pos.Z;
        double distance = Math.Sqrt(dx * dx + dz * dz);
        if (distance < 1.15 && Math.Abs(target.Pos.Y - Pos.Y) < 1.4)
        {
            attachedTo = target;
            return;
        }
        if (distance > 0)
        {
            Pos.Motion.X = dx / distance * .025;
            Pos.Motion.Z = dz / distance * .025;
        }
        if (cooldown > 0) return;
        cooldown = 6;
        var projectile = World.GetEntityType(new AssetLocation("retrotale:crumb-gloop"));
        if (World.ClassRegistry.CreateEntity(projectile) is not EntityCrumbGloop gloop) return;
        gloop.Aim(this, target);
        World.SpawnEntity(gloop);
    }

    internal static void Hurt(Entity victim, Entity source, float amount) =>
        victim.ReceiveDamage(new DamageSource { Source = EnumDamageSource.Entity, SourceEntity = source,
            Type = EnumDamageType.BluntAttack }, amount);
}

public sealed class EntityCrumbGloop : Entity
{
    private EntityCrumb? owner;
    private Vec3d speed = new();
    private float age;
    public override bool ApplyGravity => false;
    public override bool StoreWithChunk => false;

    internal void Aim(EntityCrumb crumb, Entity target)
    {
        owner = crumb;
        Pos.SetPos(crumb.Pos.X, crumb.Pos.Y + .45, crumb.Pos.Z);
        Pos.Dimension = crumb.Pos.Dimension;
        speed = new Vec3d(target.Pos.X - Pos.X, target.Pos.Y + .75 - Pos.Y, target.Pos.Z - Pos.Z).Normalize().Mul(9);
    }

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server || !Alive) return;
        age += dt;
        if (owner == null || age > 1.8f) { Die(EnumDespawnReason.Expire); return; }
        var next = Pos.AsBlockPos.Set((int)Math.Floor(Pos.X + speed.X * dt), (int)Math.Floor(Pos.Y + speed.Y * dt),
            (int)Math.Floor(Pos.Z + speed.Z * dt));
        if (World.BlockAccessor.GetBlock(next).CollisionBoxes is { Length: > 0 })
        {
            Die(EnumDespawnReason.Expire);
            return;
        }
        Pos.SetPos(Pos.X + speed.X * dt, Pos.Y + speed.Y * dt, Pos.Z + speed.Z * dt);
        var hit = World.GetNearestEntity(Pos.XYZ, .55f, 1.25f, e => e is EntityPlayer { Alive: true } &&
            e.Pos.Dimension == Pos.Dimension);
        if (hit == null) return;
        var source = owner;
        int dimension = Pos.Dimension;
        EntityCrumb.Hurt(hit, source, 3);
        if (World.Api is ICoreAPI api)
            for (int second = 2; second <= 6; second += 2)
                api.Event.RegisterCallback(_ =>
                {
                    if (hit.Alive && !hit.Teleporting && hit.Pos.Dimension == dimension &&
                        World.GetEntityById(hit.EntityId) == hit) EntityCrumb.Hurt(hit, source, 1);
                }, second * 1000);
        Die(EnumDespawnReason.Expire);
    }
}
