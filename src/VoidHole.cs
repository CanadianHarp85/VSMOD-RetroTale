using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace RetroTale;

public sealed class EntityVoidHole : Entity
{
    private const string ElectricKey = "retrotale-electric";
    private const string ClosedAtKey = "retrotale-voidhole-closes";
    private static readonly AssetLocation[] VoidCreatures =
        ["retrotale:crumb", "retrotale:crumb-gloop", "retrotale:thieflet", "retrotale:tamper", "retrotale:heist", "retrotale:witness"];
    private static readonly AssetLocation[] HauntedCreatures =
        ["rustremover:archfelkoy", "retrotale:ponder", "retrotale:darkseraph", "retrotale:wish", "retrotale:zoyette"];
    private readonly HashSet<long> released = [];
    private float elapsed;

    public override bool ApplyGravity => false;
    public override bool IsInteractable => false;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (!Alive) return;
        elapsed += dt;
        if (World.Side == EnumAppSide.Client)
        {
            if (elapsed < .09f) return;
            elapsed = 0;
            RenderColor = WatchedAttributes.GetBool(ElectricKey)
                ? ColorUtil.ToRgba(255, 78, 80, 135)
                : ColorUtil.ToRgba(255, 30, 23, 30);
            ShedParticles();
            return;
        }

        if (!WatchedAttributes.HasAttribute(ClosedAtKey))
        {
            WatchedAttributes.SetBool(ElectricKey, World.Rand.Next(20) == 0);
            WatchedAttributes.SetDouble(ClosedAtKey, World.Calendar.TotalHours + 24);
        }
        if (World.Calendar.TotalHours >= WatchedAttributes.GetDouble(ClosedAtKey))
        {
            Die(EnumDespawnReason.Expire);
            return;
        }
        if (elapsed < 45) return;
        elapsed = 0;

        var near = World.NearestPlayer(Pos.X, Pos.InternalY, Pos.Z)?.Entity;
        if (near == null || near.Pos.Dimension != Pos.Dimension || near.Pos.SquareDistanceTo(Pos) > 48 * 48) return;
        released.RemoveWhere(id => World.GetEntityById(id) is not { Alive: true });
        if (released.Count >= 4) return;

        var pool = WatchedAttributes.GetBool(ElectricKey) ? HauntedCreatures : VoidCreatures;
        var available = pool.Select(World.GetEntityType).Where(type => type != null).ToArray();
        if (available.Length == 0) return;
        var creature = World.ClassRegistry.CreateEntity(available[World.Rand.Next(available.Length)]);
        var at = Pos.AsBlockPos.AddCopy(0, 1, 0);
        if (World.BlockAccessor.GetBlock(at).Id != 0 || World.BlockAccessor.GetBlock(at.UpCopy()).Id != 0) return;
        creature.Pos.SetPos(Pos.X, Pos.Y + 1, Pos.Z);
        creature.Pos.Dimension = Pos.Dimension;
        World.SpawnEntity(creature);
        released.Add(creature.EntityId);
    }

    private void ShedParticles()
    {
        var rng = World.Rand;
        bool electric = WatchedAttributes.GetBool(ElectricKey);
        for (int i = 0; i < 4; i++)
        {
            double t = rng.NextDouble() * 2 - 1;
            var at = Pos.XYZ.AddCopy(.5 * t * Math.Cos(Pos.Yaw), 1.6 + 1.4 * t, -.5 * t * Math.Sin(Pos.Yaw));
            int tint = electric && rng.Next(4) == 0
                ? ColorUtil.ToRgba(235, 151, 161, 255)
                : ColorUtil.ToRgba(225, 18, 12, 25);
            World.SpawnParticles(new SimpleParticleProperties(1, 2, tint, at, at,
                new Vec3f(-.16f, -.1f, -.16f), new Vec3f(.16f, .23f, .16f),
                .6f, 0f, .12f, .45f, EnumParticleModel.Quad));
        }
    }
}
