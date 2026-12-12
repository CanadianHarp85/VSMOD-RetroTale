using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace RetroTale;

public sealed class EntityArchSpear : Entity
{
    private Entity? owner, target;
    private Vec3d velocity = new();
    private float age;
    private float outboundTime;
    private bool returning;
    public override bool ApplyGravity => false;
    public override bool StoreWithChunk => false;

    internal void SetFlight(Entity thrower, Entity victim)
    {
        owner = thrower;
        target = victim;
        Pos.SetPos(thrower.Pos.X, thrower.Pos.Y + 1.5, thrower.Pos.Z);
        Pos.Dimension = thrower.Pos.Dimension;
        var outbound = Direction(victim, 1.1);
        outboundTime = (float)Math.Clamp((outbound.Length() + 1) / 15, .85, 1.85);
        velocity = outbound.Normalize().Mul(15);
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
        if (returning || age > outboundTime)
        {
            returning = true;
            var back = Direction(source, 1.5);
            if (back.Length() < .7) { Die(EnumDespawnReason.Expire); return; }
            velocity = back.Normalize().Mul(18);
        }
        var origin = Pos.XYZ;
        var next = origin + velocity * dt;
        if (!returning)
        {
            var victim = target is { Alive: true, Teleporting: false } candidate &&
                candidate.Pos.Dimension == Pos.Dimension ? candidate : null;
            var aim = victim?.Pos.XYZ.AddCopy(0, 1.1, 0);
            var step = next - origin;
            int samples = Math.Max(1, (int)Math.Ceiling(step.Length() / .2));
            var blockPos = new BlockPos(0);
            for (int i = 1; i <= samples; i++)
            {
                var sample = origin + step * (i / (double)samples);
                if (HitsTerrain(sample, blockPos))
                {
                    returning = true;
                    return;
                }
                if (victim == null || aim!.SquareDistanceTo(sample) > .85 * .85) continue;
                Pos.SetPosWithDimension(sample);
                victim.ReceiveDamage(new DamageSource { Source = EnumDamageSource.Entity, SourceEntity = this,
                    CauseEntity = source, Type = EnumDamageType.PiercingAttack, DamageTier = 3 },
                    ResoluteGuardians.IsHighArch(source) ? 10 : 9);
                returning = true;
                return;
            }
        }
        Pos.SetPosWithDimension(next);
        Orient(velocity);
    }

    private bool HitsTerrain(Vec3d point, BlockPos pos)
    {
        var blocks = World.BlockAccessor;
        pos.SetAndCorrectDimension(point);
        if (!blocks.IsValidPos(pos) || pos.dimension != Pos.Dimension) return true;
        var boxes = blocks.GetBlock(pos).GetCollisionBoxes(blocks, pos);
        if (boxes == null) return false;
        double x = point.X - pos.X, y = point.Y - pos.InternalY, z = point.Z - pos.Z;
        return boxes.Any(box => x >= box.X1 && x <= box.X2 && y >= box.Y1 && y <= box.Y2 &&
            z >= box.Z1 && z <= box.Z2);
    }

    private Vec3d Direction(Entity entity, double height) =>
        new(entity.Pos.X - Pos.X, entity.Pos.Y + height - Pos.Y, entity.Pos.Z - Pos.Z);

    private void Orient(Vec3d travel)
    {
        Pos.Yaw = (float)Math.Atan2(travel.X, travel.Z);
        Pos.Pitch = (float)Math.Atan2(travel.Y, Math.Sqrt(travel.X * travel.X + travel.Z * travel.Z));
    }
}
