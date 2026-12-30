using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace RetroTale;

/// <summary>
/// A chain of bright cubes. Left alone it creeps along, smaller than a block. Hurt it and it doubles in size every second
/// for three seconds. It gives up on anyone who gets 16 blocks away, but a ranged hit splits it into smaller ones that
/// follow for 70 blocks.
/// </summary>
public sealed class EntityLycuv : EntityAgent
{
    internal const string ScaleKey = "retrotale-lycuv-scale";
    private const string BroodKey = "retrotale-lycuv-brood";
    private const float FullScale = 8, ShardScale = 1.6f;
    private const double GiveUp = 16, ShardGiveUp = 70;

    private Entity? foe;
    private float shown;
    private float cooldown;
    private float windup;
    private float roam;
    private Vec3d? goal;

    private bool Shard => Attributes.HasAttribute(BroodKey);
    private float Rest => Shard ? ShardScale : 1;
    internal float Scale
    {
        get => WatchedAttributes.GetFloat(ScaleKey, 1);
        private set { if (Math.Abs(value - Scale) > .001f) WatchedAttributes.SetFloat(ScaleKey, value); }
    }
    internal bool Angry => foe != null;

    public override byte[]? LightHsv { get; set; } = [22, 5, 7];

    public override void Initialize(EntityProperties properties, ICoreAPI api, long chunk)
    {
        base.Initialize(properties, api, chunk);
        if (api.Side == EnumAppSide.Server) Scale = Rest;
        Resize();
    }

    /// <summary>The body grows with the model. Its feet stay slim enough to climb between trees.</summary>
    private void Resize()
    {
        float scale = Scale;
        if (Math.Abs(shown - scale) < .001f) return;
        shown = scale;
        Properties.Client.Size = scale;
        SetCollisionBox(Math.Min(.7f * scale, 2.4f), Math.Min(.6f * scale, 4));
        SetSelectionBox(1.15f * scale, .95f * scale);
    }

    public override void OnGameTick(float dt)
    {
        Senses.Rest(this);
        base.OnGameTick(dt);
        Resize();
        if (World.Side != EnumAppSide.Server || !Alive) return;
        dt = Math.Min(dt, .2f);
        cooldown -= dt;
        double limit = Shard ? ShardGiveUp : GiveUp;
        if (foe is { } gone && (!gone.Alive || gone.Pos.Dimension != Pos.Dimension || gone is EntityPlayer && !Senses.IsHuntable(gone, Pos.Dimension) ||
            Pos.DistanceTo(gone.Pos) > limit)) Calm();

        // Doubling once a second is the same as growing by a factor of 2^dt.
        Scale = foe != null && !Shard ? Math.Min(FullScale, Scale * MathF.Pow(2, dt)) : Math.Max(Rest, Scale * MathF.Pow(2, -dt));
        Senses.Animate(this, "frenzy", foe != null);
        if (foe is { } target) Hunt(target, dt);
        else Creep(dt);
    }

    private void Calm()
    {
        foe = null;
        windup = 0;
        goal = null;
    }

    private void Hunt(Entity target, float dt)
    {
        double dx = target.Pos.X - Pos.X, dz = target.Pos.Z - Pos.Z, away = Math.Sqrt(dx * dx + dz * dz), reach = 1.2 + .8 * Scale;
        if (windup > 0)
        {
            windup -= dt;
            if (windup > 0) return;
            if (away <= reach + 1 && Math.Abs(target.Pos.Y - Pos.Y) < 2 + Scale) Strike(target);
            return;
        }
        if (away <= reach && cooldown <= 0 && Math.Abs(target.Pos.Y - Pos.Y) < 2 + Scale)
        {
            Pos.Yaw = (float)Math.Atan2(dx, dz);
            windup = .45f;
            cooldown = Shard ? 1.5f : 1.9f;
            AnimManager.StartAnimation("lash");
            return;
        }
        bool near = away < reach * .7;
        Senses.Animate(this, "walk", !near);
        if (!near) Senses.Walk(this, target.Pos.XYZ, Shard ? .042 : .024 + .003 * Scale);
    }

    private void Strike(Entity target)
    {
        float damage = Shard ? 3 : 2 + .8f * Scale;
        World.PlaySoundAt(new AssetLocation("game:sounds/player/strike"), this, null, true, 24, .8f);
        target.ReceiveDamage(new DamageSource
        {
            Source = EnumDamageSource.Entity, SourceEntity = this, Type = EnumDamageType.BluntAttack,
            DamageTier = Shard ? 1 : 3, KnockbackStrength = Shard ? .5f : 1.2f
        }, damage);
    }

    private void Creep(float dt)
    {
        roam -= dt;
        if (roam <= 0)
        {
            roam = 5 + 8 * (float)World.Rand.NextDouble();
            goal = World.Rand.Next(3) == 0 ? null : Pos.XYZ.AddCopy(World.Rand.Next(-9, 10), 0, World.Rand.Next(-9, 10));
        }
        if (goal != null && Pos.HorDistanceTo(goal) < .7) goal = null;
        Senses.Animate(this, "walk", goal != null);
        if (goal != null) Senses.Walk(this, goal, .007);
    }

    public override bool ReceiveDamage(DamageSource source, float damage)
    {
        bool hurt = base.ReceiveDamage(source, damage);
        if (!hurt || World.Side != EnumAppSide.Server || source.GetCauseEntity() is not { } cause || cause == this || cause is EntityLycuv) return hurt;
        if (foe == null) World.PlaySoundAt(new AssetLocation("game:sounds/effect/tempstab-drain"), this, null, true, 32, .7f);
        foe = cause;
        bool ranged = source.SourceEntity != null && source.SourceEntity != cause;
        if (ranged && Alive && !Shard) Split(cause);
        return hurt;
    }

    /// <summary>Breaks apart into smaller ones that already know who shot. They share what health is left.</summary>
    private void Split(Entity cause)
    {
        if (World.GetEntityType(Code) is not { } type) return;
        const int count = 5;
        float health = Math.Max(8, (GetBehavior<Vintagestory.GameContent.EntityBehaviorHealth>()?.Health ?? 60) / count);
        World.PlaySoundAt(new AssetLocation("game:sounds/block/glass"), this, null, true, 32);
        for (int i = 0; i < count; i++)
        {
            var part = (EntityLycuv)World.ClassRegistry.CreateEntity(type);
            double angle = Math.Tau * i / count;
            part.Pos.SetFrom(Pos);
            part.Pos.X += Math.Cos(angle) * .8;
            part.Pos.Z += Math.Sin(angle) * .8;
            part.Pos.Y += .3;
            part.Pos.Motion.Set(Math.Cos(angle) * .12, .16, Math.Sin(angle) * .12);
            part.Attributes.SetLong(BroodKey, EntityId);
            World.SpawnEntity(part);
            if (part.GetBehavior<Vintagestory.GameContent.EntityBehaviorHealth>() is { } body) body.Health = Math.Min(body.MaxHealth, health);
            part.foe = cause;
        }
        Die(EnumDespawnReason.Removed);
    }

    /// <summary>A brood leaves one Factor between them: the last one to fall drops it.</summary>
    public override ItemStack[] GetDrops(IWorldAccessor world, BlockPos pos, IPlayer byPlayer)
    {
        if (Shard && world is IServerWorldAccessor here && here.LoadedEntities.Values.Any(other => other is EntityLycuv { Alive: true } kin && kin != this &&
            kin.Attributes.GetLong(BroodKey) == Attributes.GetLong(BroodKey))) return [];
        return base.GetDrops(world, pos, byPlayer);
    }
}
