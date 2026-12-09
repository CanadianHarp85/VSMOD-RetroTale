using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace RetroTale;

public sealed class EntityArchSpear : Entity
{
    private Entity? owner, target;
    private Vec3d velocity = new();
    private float age;
    private bool returning;
    public override bool ApplyGravity => false;
    public override bool StoreWithChunk => false;

    internal void SetFlight(Entity thrower, Entity victim)
    {
        owner = thrower;
        target = victim;
        Pos.SetPos(thrower.Pos.X, thrower.Pos.Y + 1.5, thrower.Pos.Z);
        Pos.Dimension = thrower.Pos.Dimension;
        velocity = Direction(victim, 1.1).Normalize().Mul(15);
        Orient(velocity);
    }

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server || !Alive) return;
        age += dt;
        if (owner is not { Alive: true } source || source.Pos.Dimension != Pos.Dimension || age > 4)
        {
            Die(EnumDespawnReason.Expire);
            return;
        }
        if (returning || age > .85f)
        {
            returning = true;
            var back = Direction(source, 1.5);
            if (back.Length() < .7) { Die(EnumDespawnReason.Expire); return; }
            velocity = back.Normalize().Mul(18);
        }
        var next = new Vec3d(Pos.X + velocity.X * dt, Pos.InternalY + velocity.Y * dt, Pos.Z + velocity.Z * dt);
        if (!returning && World.BlockAccessor.GetBlock(new BlockPos(0).SetAndCorrectDimension(next)).SideSolid.All)
        {
            returning = true;
            return;
        }
        Pos.SetPos(Pos.X + velocity.X * dt, Pos.Y + velocity.Y * dt, Pos.Z + velocity.Z * dt);
        Orient(velocity);
        if (returning || target is not { Alive: true, Teleporting: false } victim ||
            victim.Pos.Dimension != Pos.Dimension || Direction(victim, 1.1).Length() > .85) return;
        victim.ReceiveDamage(new DamageSource { Source = EnumDamageSource.Entity, SourceEntity = this,
            CauseEntity = source, Type = EnumDamageType.PiercingAttack, DamageTier = 3 }, 9);
        returning = true;
    }

    private Vec3d Direction(Entity entity, double height) =>
        new(entity.Pos.X - Pos.X, entity.Pos.Y + height - Pos.Y, entity.Pos.Z - Pos.Z);

    private void Orient(Vec3d travel)
    {
        Pos.Yaw = (float)Math.Atan2(travel.X, travel.Z);
        Pos.Pitch = (float)Math.Atan2(travel.Y, Math.Sqrt(travel.X * travel.X + travel.Z * travel.Z));
    }
}
