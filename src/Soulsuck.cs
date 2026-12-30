using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace RetroTale;

/// <summary>
/// Draws loose items and creatures toward whoever inhales. The server moves everything except players: a player's own
/// client decides where they stand, so each client reads the inhaler's synced radius and moves only its own player.
/// </summary>
public sealed class Soulsuck : ModSystem
{
    private const string RadiusKey = "retrotale-soulsuck";
    private const float TopSpeed = .055f;
    private const float Pull = .016f;
    private ICoreServerAPI? server;
    private readonly HashSet<long> active = [];
    private float particles;

    public override void StartClientSide(ICoreClientAPI api) =>
        api.Event.RegisterGameTickListener(dt =>
        {
            if (api.World.Player is not { Entity: { Alive: true } me } player ||
                player.WorldData.CurrentGameMode is EnumGameMode.Creative or EnumGameMode.Spectator || me.MountedOn != null) return;
            foreach (var source in api.World.LoadedEntities.Values)
            {
                float radius = source.WatchedAttributes.GetFloat(RadiusKey);
                // A player's Factor leaves other players alone.
                if (radius > 0 && source.Alive && source is not EntityPlayer) Draw(source, me, radius, dt);
            }
        }, 20);

    public override void StartServerSide(ICoreServerAPI api)
    {
        server = api;
        api.Event.RegisterGameTickListener(Tick, 50);
    }

    internal void Set(Entity source, float radius)
    {
        if (source.WatchedAttributes.GetFloat(RadiusKey) != radius) source.WatchedAttributes.SetFloat(RadiusKey, radius);
        if (radius > 0) active.Add(source.EntityId);
        else active.Remove(source.EntityId);
    }

    private void Tick(float dt)
    {
        if (active.Count == 0 || server == null) return;
        particles += dt;
        bool show = particles > .15f;
        if (show) particles = 0;
        foreach (long id in active.ToArray())
        {
            var source = server.World.GetEntityById(id);
            float radius = source?.WatchedAttributes.GetFloat(RadiusKey) ?? 0;
            if (source is not { Alive: true } || radius <= 0)
            {
                active.Remove(id);
                continue;
            }
            foreach (var victim in server.World.GetEntitiesAround(source.Pos.XYZ, radius, radius, CanMove))
                if (victim != source && victim.Code != source.Code) Draw(source, victim, radius, dt);
            if (show) Motes(source, radius);
        }
    }

    private static bool CanMove(Entity entity) => entity is EntityItem or EntityProjectile ||
        entity is EntityAgent { Alive: true } and not EntityPlayer && entity.GetBehavior<EntityBehaviorBoss>() == null &&
        entity.IsInteractable;

    private static Vec3d Mouth(Entity source) => source.Pos.XYZ.AddCopy(0, source.SelectionBox.Y2 * (source is EntityPlayer ? .6 : .5), 0);

    private static void Draw(Entity source, Entity victim, float radius, float dt)
    {
        if (victim.Pos.Dimension != source.Pos.Dimension) return;
        var way = Mouth(source) - victim.Pos.XYZ.AddCopy(0, victim.SelectionBox.Y2 / 2, 0);
        double distance = way.Length();
        if (distance > radius || distance < 1.6 || !ResoluteGuardians.ClearLine(source, victim)) return;
        way.Mul(1 / distance);
        var motion = victim.Pos.Motion;
        // The pull tops out, so a victim in the air does not keep gaining speed.
        double strength = 1.15 - .65 * distance / radius;
        double speed = motion.X * way.X + motion.Z * way.Z;
        double add = Math.Clamp(TopSpeed * strength - speed, 0, Pull * strength * dt * 60);
        motion.X += way.X * add;
        motion.Z += way.Z * add;
        // Ground friction would hold a loose item in place, so it lifts off first.
        double lift = victim is EntityItem && victim.OnGround ? .05 : way.Y * TopSpeed * strength * .6;
        if (motion.Y < lift) motion.Y = Math.Min(lift, motion.Y + (victim is EntityItem ? .05 : Pull * .4 * dt * 60));
    }

    private void Motes(Entity source, float radius)
    {
        var random = server!.World.Rand;
        var mouth = Mouth(source);
        for (int i = 0; i < 5; i++)
        {
            double angle = random.NextDouble() * Math.Tau, reach = radius * (.25 + random.NextDouble() * .6);
            var from = mouth.AddCopy(Math.Cos(angle) * reach, random.NextDouble() * 3 - 1.2, Math.Sin(angle) * reach);
            var way = (mouth - from).ToVec3f();
            way.Mul(1 / 1.1f);
            server.World.SpawnParticles(new SimpleParticleProperties(1, 2, ColorUtil.ToRgba(190, 34, 14, 26), from, from.AddCopy(.4, .4, .4),
                way, way, 1.1f, 0, .18f, .42f, EnumParticleModel.Quad)
            {
                OpacityEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, -120),
                WithTerrainCollision = false
            });
        }
    }
}
