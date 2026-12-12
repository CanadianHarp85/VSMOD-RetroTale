using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace RetroTale;

internal sealed class TemporalSmite(Vec3d center, int dimension)
{
    private const int PulseCount = 8;
    private const float Interval = .25f;
    private static readonly int Light = ColorUtil.ToRgba(250, 100, 226, 216);
    private static readonly int Core = ColorUtil.ToRgba(255, 202, 255, 237);
    private int nextPulse;
    private float elapsed;

    // A large fixed beam and four smaller beams sweeping around it over two seconds.
    internal bool Tick(float dt, Entity caster)
    {
        if (!caster.Alive || caster.Pos.Dimension != dimension) return false;
        elapsed += dt;
        while (nextPulse < PulseCount && elapsed >= nextPulse * Interval)
            Pulse(caster, nextPulse++);
        return elapsed < PulseCount * Interval;
    }

    private void Pulse(Entity caster, int index)
    {
        var world = caster.World;
        DrawBeam(world, center, 1.2, Core, 12);
        var satellites = new Vec3d[4];
        for (int i = 0; i < satellites.Length; i++)
        {
            double heading = index * .46 + i * Math.PI / 2;
            var satellite = center.AddCopy(Math.Cos(heading) * 3, 0, Math.Sin(heading) * 3);
            satellites[i] = satellite;
            DrawBeam(world, satellite, .42, Light, 4);
        }

        foreach (var player in world.AllOnlinePlayers)
        {
            if (player.WorldData.CurrentGameMode != EnumGameMode.Survival ||
                player.Entity is not { Alive: true, Teleporting: false } target ||
                target.Pos.Dimension != dimension || Math.Abs(target.Pos.InternalY - center.Y) > 12) continue;
            if (target.Pos.XYZ.HorizontalSquareDistanceTo(center.X, center.Z) > 1.2 * 1.2 &&
                !satellites.Any(beam => target.Pos.XYZ.HorizontalSquareDistanceTo(beam.X, beam.Z) <= .7 * .7)) continue;

            target.ReceiveDamage(new DamageSource
            {
                Source = EnumDamageSource.Entity,
                SourceEntity = caster,
                Type = EnumDamageType.Electricity,
                DamageTier = 3
            }, 7);
        }
    }

    private static void DrawBeam(IWorldAccessor world, Vec3d center, double width, int color, int quantity)
    {
        for (int height = 0; height < 16; height += 2)
        {
            world.SpawnParticles(new SimpleParticleProperties(quantity, quantity, color,
                center.AddCopy(-width, height, -width), center.AddCopy(width, height + 2, width),
                new Vec3f(-.06f, -.30f, -.06f), new Vec3f(.06f, -.07f, .06f), .45f,
                0, .10f, .28f, EnumParticleModel.Quad) { LightEmission = color });
        }
    }
}
