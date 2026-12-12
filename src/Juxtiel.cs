using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace RetroTale;

public sealed class EntityJuxtiel : EntityAgent
{
    private const double AttackRange = 26;
    private const double BurstRadius = 12;
    private float cooldown = 2;
    private int attack;
    private float stormElapsed;
    private int stormStrikes;
    private Vec3d? fistTarget;
    private float fistDelay;
    private TemporalSmite? smite;
    private bool IsArchfelkoy => Code?.Path == "archfelkoy";

    public override bool ApplyGravity => !Alive;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side == EnumAppSide.Client && IsArchfelkoy)
        {
            RenderColor = ColorUtil.ToRgba(255, 164, 49, 56);
            return;
        }
        if (World.Side != EnumAppSide.Server || !Alive) return;

        GroundHover.Update(this);
        UpdateMagic(dt);
        if (smite != null && !smite.Tick(dt, this)) smite = null;
        cooldown -= dt;
        if (cooldown > 0) return;

        var target = Victims().Where(entity => entity.Pos.XYZ.SquareDistanceTo(Pos.XYZ) <= AttackRange * AttackRange &&
                ResoluteGuardians.ClearLine(this, entity))
            .MinBy(entity => entity.Pos.XYZ.SquareDistanceTo(Pos.XYZ));
        if (target == null)
        {
            cooldown = .5f;
            return;
        }

        cooldown = 5;
        AnimManager.StartAnimation("attack");
        switch (attack++ % (IsArchfelkoy ? 5 : 7))
        {
            case 0:
                var type = World.GetEntityType(new AssetLocation("retrotale:arch-spear"));
                if (type != null && World.ClassRegistry.CreateEntity(type) is EntityArchSpear spear)
                {
                    spear.SetFlight(this, target);
                    World.SpawnEntity(spear);
                }
                break;
            case 1:
                Flash(target.Pos.XYZ, 28);
                Strike(target, IsArchfelkoy ? 10 : 18);
                break;
            case 2:
                if (target.GetBehavior<EntityBehaviorHealth>() is { Health: > 1 } health)
                    health.Health = Math.Max(1, health.Health * .5f);
                Flash(target.Pos.XYZ, 36);
                break;
            case 3:
                stormElapsed = 0;
                stormStrikes = 7;
                break;
            case 4:
                fistTarget = target.Pos.XYZ.Clone();
                fistDelay = .8f;
                Flash(fistTarget, 16);
                var fistType = World.GetEntityType(new AssetLocation("rustremover:ritualfist"));
                if (fistType != null)
                {
                    var fist = World.ClassRegistry.CreateEntity(fistType);
                    fist.Pos.SetPosWithDimension(fistTarget.AddCopy(0, 8, 0));
                    World.SpawnEntity(fist);
                }
                break;
            case 5:
                Burst(Victims());
                break;
            case 6:
                smite = new TemporalSmite(target.Pos.XYZ.Clone(), Pos.Dimension);
                break;
        }
    }

    private IEnumerable<EntityPlayer> Victims() => World.AllOnlinePlayers.OfType<IServerPlayer>()
        .Where(player => player.WorldData.CurrentGameMode == EnumGameMode.Survival &&
            player.Entity is { Alive: true, Teleporting: false } entity && entity.Pos.Dimension == Pos.Dimension)
        .Select(player => player.Entity);

    private void UpdateMagic(float dt)
    {
        if (stormStrikes > 0)
        {
            stormElapsed += dt;
            while (stormStrikes > 0 && stormElapsed + .0001f >= (7 - stormStrikes) / 3f)
            {
                RotateLightning((7 - stormStrikes) * .5);
                stormStrikes--;
            }
        }

        if (fistTarget is not { } center) return;
        fistDelay -= dt;
        if (fistDelay > 0) return;
        fistTarget = null;
        var color = ColorUtil.ToRgba(235, 230, 41, 55);
        for (int knuckle = -2; knuckle <= 2; knuckle++)
        {
            double x = knuckle * .85;
            World.SpawnParticles(new SimpleParticleProperties(18, 22, color,
                center.AddCopy(x - .36, .3, -.65), center.AddCopy(x + .36, 1.5, .78),
                new Vec3f(-.1f, -.7f, -.1f), new Vec3f(.1f, -.2f, .1f), .5f, 0, .38f, .62f,
                EnumParticleModel.Cube));
        }
        World.SpawnParticles(new SimpleParticleProperties(40, 48, color,
            center.AddCopy(-2, 1.25, -.65), center.AddCopy(2, 3, .95),
            new Vec3f(-.1f, -.8f, -.1f), new Vec3f(.1f, -.3f, .1f), .55f, 0, .45f, .75f,
            EnumParticleModel.Cube));
        World.PlaySoundAt(new AssetLocation("game:sounds/weather/lightning-verynear"), center.X, center.Y, center.Z,
            null, false, 42, .65f);
        foreach (var player in Victims())
            if (player.Pos.XYZ.SquareDistanceTo(center) <= 12.25)
                Strike(player, IsArchfelkoy ? 16 : 30, EnumDamageType.BluntAttack);
    }

    private void RotateLightning(double rotation)
    {
        double radius = IsArchfelkoy ? 7 : 11;
        var struck = new HashSet<long>();
        var players = Victims().ToArray();
        for (int point = 0; point < 7; point++)
        {
            double angle = rotation + point * 2 * Math.PI / 7;
            var center = Pos.XYZ.AddCopy(Math.Cos(angle) * radius, 0, Math.Sin(angle) * radius);
            for (int height = 0; height <= 14; height += 2)
                Flash(center.AddCopy(Math.Sin(height + rotation) * .35, height, 0), 3, true);
            foreach (var player in players)
            {
                double dx = player.Pos.X - center.X, dz = player.Pos.Z - center.Z;
                if (dx * dx + dz * dz <= 2.25 && Math.Abs(player.Pos.InternalY - center.Y) < 14 &&
                    struck.Add(player.EntityId))
                    Strike(player, IsArchfelkoy ? 4 : 8);
            }
        }
    }

    private void Burst(IEnumerable<EntityPlayer> players)
    {
        for (int point = 0; point < 24; point++)
        {
            double angle = point * Math.PI / 12;
            Flash(Pos.XYZ.AddCopy(Math.Cos(angle) * BurstRadius, 0, Math.Sin(angle) * BurstRadius), 5);
        }
        foreach (var player in players)
        {
            if (player.Pos.XYZ.SquareDistanceTo(Pos.XYZ) <= BurstRadius * BurstRadius &&
                ResoluteGuardians.ClearLine(this, player))
                Strike(player, 22);
        }
    }

    private void Strike(Entity target, float damage, EnumDamageType type = EnumDamageType.Electricity) => target.ReceiveDamage(new DamageSource
    {
        Source = EnumDamageSource.Entity,
        SourceEntity = this,
        Type = type,
        DamageTier = 3
    }, damage);

    private void Flash(Vec3d at, int quantity, bool red = false)
    {
        World.SpawnParticles(new SimpleParticleProperties(quantity, quantity,
            red ? ColorUtil.ToRgba(255, 255, 40, 46) : ColorUtil.ToRgba(255, 211, 117, 66),
            at.AddCopy(-.3, 0, -.3), at.AddCopy(.3, 2, .3), new Vec3f(-.15f, .05f, -.15f),
            new Vec3f(.15f, .4f, .15f), .6f, 0, .12f, .24f, EnumParticleModel.Quad)
        { LightEmission = red ? ColorUtil.ToRgba(255, 255, 55, 65) : ColorUtil.ToRgba(255, 255, 185, 105) });
    }
}

public sealed class EntityRitualFist : Entity
{
    private float age;
    public override bool ApplyGravity => false;
    public override bool StoreWithChunk => false;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server || !Alive) return;

        Pos.Y -= Math.Clamp(.8f - age, 0, dt) * 10;
        age += dt;
        if (age >= .92f) Die(EnumDespawnReason.Expire);
    }
}
