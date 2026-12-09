using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace RetroTale;

public sealed class EntityBulk : EntityAgent
{
    internal static readonly AssetLocation CodeForSpawn = new("retrotale:bulk");
    private static readonly AssetLocation WindupSound = new("game:sounds/creature/drifter-aggro2");
    private static readonly AssetLocation ImpactSound = new("game:sounds/creature/shiver/thump1");
    private const float Radius = 4;
    private float cooldown = 4;
    private float windup;
    private float airborne;
    private float liftOffY;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server || !Alive) return;
        if (airborne > 0)
        {
            airborne += dt;
            if (airborne > 2)
            {
                airborne = 0;
                AnimManager.StopAnimation("slam");
            }
            else if (airborne > .3f && OnGround && Pos.Y <= liftOffY + .25)
            {
                airborne = 0;
                Slam();
            }
            return;
        }

        if (windup > 0)
        {
            windup -= dt;
            if (windup > 0) return;
            if (!OnGround)
            {
                AnimManager.StopAnimation("slam");
                return;
            }
            liftOffY = (float)Pos.Y;
            Pos.Motion.Y = .23;
            airborne = dt;
            return;
        }

        cooldown -= dt;
        if (cooldown > 0 || !OnGround) return;
        cooldown = 1;
        if (World.GetNearestEntity(Pos.XYZ, Radius, 2f, IsOpponent) == null ||
            World.BlockAccessor.GetBlock(Pos.AsBlockPos.AddCopy(0, 4, 0)).CollisionBoxes is { Length: > 0 })
            return;
        cooldown = 10;
        windup = .67f;
        AnimManager.StartAnimation("slam");
        World.PlaySoundAt(WindupSound, this, null, false, 20, .8f);
    }

    private bool IsOpponent(Entity entity) => entity is EntityPlayer { Alive: true, Teleporting: false } &&
        entity.Pos.Dimension == Pos.Dimension;

    private void Slam()
    {
        World.PlaySoundAt(ImpactSound, this, null, false, 24, 1f);
        foreach (var player in World.AllOnlinePlayers)
        {
            if (player.Entity is not { } victim || !IsOpponent(victim) ||
                Math.Abs(victim.Pos.Y - Pos.Y) > 1.8) continue;
            double dx = victim.Pos.X - Pos.X, dz = victim.Pos.Z - Pos.Z;
            double distance = Math.Sqrt(dx * dx + dz * dz);
            if (distance > Radius || !ClearImpact(victim)) continue;
            var damage = new DamageSource
            {
                Source = EnumDamageSource.Entity,
                SourceEntity = this,
                Type = EnumDamageType.BluntAttack,
                DamageTier = 3
            };
            victim.ReceiveDamage(damage, (float)(15 - distance));
        }
    }

    private bool ClearImpact(Entity victim)
    {
        var start = Pos.AsBlockPos.UpCopy();
        var end = victim.Pos.AsBlockPos.UpCopy();
        int dx = end.X - start.X, dz = end.Z - start.Z, dy = end.Y - start.Y;
        int count = Math.Max(Math.Max(Math.Abs(dx), Math.Abs(dz)), Math.Abs(dy));
        for (int i = 1; i < count; i++)
        {
            var step = start.AddCopy((int)Math.Round(dx * i / (double)count),
                (int)Math.Round(dy * i / (double)count), (int)Math.Round(dz * i / (double)count));
            if (World.BlockAccessor.GetBlock(step).SideSolid.All) return false;
        }
        return true;
    }
}
