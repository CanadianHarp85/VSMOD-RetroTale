using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace RetroTale;

public sealed class Wishes : ModSystem
{
    internal static readonly AssetLocation Code = new("retrotale:wish");

    public override void Start(ICoreAPI api) => api.RegisterEntity("RetroTaleWish", typeof(EntityWish));

    public override void StartServerSide(ICoreServerAPI api) =>
        api.Event.RegisterGameTickListener(_ => SpawnNearPlayers(api), 20000);

    private static void SpawnNearPlayers(ICoreServerAPI api)
    {
        var world = api.World;
        var blocks = world.BlockAccessor;
        if (world.GetEntityType(Code) is not { } type) return;
        var retro = api.ModLoader.GetModSystem<RetroSystem>();
        foreach (var player in world.AllOnlinePlayers)
        {
            if (player.Entity is not { Alive: true } viewer ||
                player.WorldData.CurrentGameMode == EnumGameMode.Spectator) continue;

            var origin = viewer.Pos.AsBlockPos;
            bool haunted = retro.IsHauntedDimension(origin.dimension);
            if ((!haunted && origin.dimension != 0) || world.Rand.Next(haunted ? 3 : 24) != 0) continue;
            int nearby = world.GetEntitiesAround(viewer.Pos.XYZ, 40, 16,
                e => e.Alive && e.Pos.Dimension == origin.dimension && e.Code == Code).Length;
            if (nearby >= 12) continue;

            for (int i = 0; i < 40; i++)
            {
                var site = origin.AddCopy(world.Rand.Next(-22, 23), world.Rand.Next(-3, 4), world.Rand.Next(-22, 23));
                if (origin.DistanceSqTo(site.X, site.Y, site.Z) < 64 || !blocks.IsValidPos(site) || blocks.GetChunkAtBlockPos(site) == null)
                    continue;

                if (!haunted)
                {
                    if (blocks.GetBlock(site).Code?.Path.StartsWith("waterlily", StringComparison.Ordinal) != true)
                        continue;
                    site = site.UpCopy();
                }
                if (!blocks.IsValidPos(site) || blocks.GetBlock(site).Id != 0 ||
                    blocks.GetBlock(site, BlockLayersAccess.Fluid).Id != 0) continue;

                int count = Math.Min(12 - nearby, haunted ? world.Rand.Next(3, 6) : world.Rand.Next(2, 5));
                for (int spawn = 0; spawn < count; spawn++)
                {
                    var wish = world.ClassRegistry.CreateEntity(type);
                    wish.Pos.SetPos(site.X + .2 + world.Rand.NextDouble() * .6,
                        site.Y + .15 + world.Rand.NextDouble() * .7, site.Z + .2 + world.Rand.NextDouble() * .6);
                    wish.Pos.Dimension = site.dimension;
                    world.SpawnEntity(wish);
                }
                break;
            }
        }
    }
}

public sealed class EntityWish : EntityAgent
{
    private const double GatherRadius = 2.25;
    private BlockPos? lamp;
    private Vec3d? origin;
    private float tick;
    private float flicker;
    private float hitCooldown;

    public override bool ApplyGravity => !Alive;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (!Alive) return;
        if (World.Side == EnumAppSide.Client)
        {
            flicker -= dt;
            if (flicker > 0) return;
            flicker = .05f + World.Rand.NextSingle() * .24f;
            int shade = World.Rand.Next(18) switch { 0 => 255, 1 or 2 => 58, _ => 3 };
            RenderColor = ColorUtil.ToRgba(255, shade, shade, shade);
            return;
        }

        origin ??= Pos.XYZ.Clone();
        hitCooldown -= dt;
        tick -= dt;
        if (tick <= 0)
        {
            tick = .8f + World.Rand.NextSingle() * .4f;
            if (lamp == null || !EmitsLight(lamp)) lamp = FindLamp();
            if (lamp != null) CheckGathering();
        }

        var player = World.AllOnlinePlayers.Where(p => p.WorldData.CurrentGameMode == EnumGameMode.Survival &&
            p.Entity is { Alive: true } && p.Entity.Pos.Dimension == Pos.Dimension &&
            p.Entity.Pos.SquareDistanceTo(Pos) < 36).MinBy(p => p.Entity.Pos.SquareDistanceTo(Pos))?.Entity;
        if (hitCooldown <= 0 && player != null && player.Pos.XYZ.AddCopy(0, 1, 0).SquareDistanceTo(Pos.XYZ) < 1.25 &&
            ResoluteGuardians.ClearLine(this, player))
        {
            hitCooldown = 1.25f;
            player.ReceiveDamage(new DamageSource
            {
                Source = EnumDamageSource.Entity, SourceEntity = this, Type = EnumDamageType.PiercingAttack
            }, 1);
        }

        double phase = World.ElapsedMilliseconds * .0015 + EntityId % 31;
        var aim = lamp != null ? LampCenter(lamp).AddCopy(Math.Cos(phase) * 1.35, .65 + Math.Sin(phase * .7) * .34,
                Math.Sin(phase) * 1.35) :
            player != null ? player.Pos.XYZ.AddCopy(0, 1, 0) :
                origin.AddCopy(Math.Cos(phase), Math.Sin(phase * .8) * .37, Math.Sin(phase));
        var step = aim - Pos.XYZ;
        double distance = step.Length();
        if (distance < .025) return;
        var next = Pos.XYZ + step * (Math.Min(distance, dt * 3.25) / distance);
        if (!World.CollisionTester.IsColliding(World.BlockAccessor, CollisionBox, next, false))
            Pos.SetPosWithDimension(next);
    }

    private void CheckGathering()
    {
        if (lamp == null) return;
        var center = LampCenter(lamp);
        var nearby = World.GetEntitiesAround(center, (float)GatherRadius, (float)GatherRadius, e =>
            e is EntityWish { Alive: true } wish && wish.Pos.Dimension == Pos.Dimension &&
            wish.lamp?.Equals(lamp) == true && wish.Pos.XYZ.SquareDistanceTo(center) <= GatherRadius * GatherRadius);
        if (nearby.Length < 5) return;
        World.BlockAccessor.BreakBlock(lamp.Copy(), null);
        lamp = null;
    }

    private BlockPos? FindLamp()
    {
        var origin = Pos.AsBlockPos;
        var at = origin.Copy();
        BlockPos? closest = null;
        double distance = 26;
        for (int x = -5; x <= 5; x++)
        for (int y = -3; y <= 3; y++)
        for (int z = -5; z <= 5; z++)
        {
            at.Set(origin.X + x, origin.Y + y, origin.Z + z);
            double d = Pos.XYZ.SquareDistanceTo(LampCenter(at));
            if (d >= distance || !EmitsLight(at)) continue;
            closest = at.Copy();
            distance = d;
        }
        return closest;
    }

    private bool EmitsLight(BlockPos at)
    {
        var blocks = World.BlockAccessor;
        return blocks.IsValidPos(at) && blocks.GetChunkAtBlockPos(at) != null &&
            blocks.GetBlock(at).GetLightHsv(blocks, at, null) is { Length: >= 3 } hsv && hsv[2] > 0;
    }

    private static Vec3d LampCenter(BlockPos at) => new(at.X + .5, at.InternalY + .5, at.Z + .5);
}
