using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace RetroTale;

public sealed class FactionCreatures : ModSystem
{
    internal static readonly AssetLocation Scarab = new("retrotale:red-scarab");
    internal static readonly AssetLocation Shroomlord = new("retrotale:shroomlord");
    internal static readonly AssetLocation Sod = new("retrotale:sod");

    public override void Start(ICoreAPI api)
    {
        api.RegisterEntity("RetroTaleRedScarab", typeof(EntityRedScarab));
        api.RegisterEntity("RetroTaleShroomlord", typeof(EntityShroomlord));
    }

    public override void StartServerSide(ICoreServerAPI api) =>
        api.Event.RegisterGameTickListener(_ => FindScarabPerches(api), 30000);

    public override void StartClientSide(ICoreClientAPI api)
    {
        var hud = new ShroomlordHud(api);
        api.Event.RegisterGameTickListener(_ => hud.Refresh(), 200);
        api.Event.LeaveWorld += () => hud.TryClose();
    }

    private static void FindScarabPerches(ICoreServerAPI api)
    {
        if (api.World.GetEntityType(Scarab) is not { } type) return;
        var random = api.World.Rand;
        var blocks = api.World.BlockAccessor;
        foreach (var player in api.World.AllOnlinePlayers)
        {
            if (player.Entity is not { Alive: true } entity || entity.Pos.Dimension != 0 ||
                player.WorldData.CurrentGameMode == EnumGameMode.Spectator || random.Next(5) != 0 ||
                api.World.GetEntitiesAround(entity.Pos.XYZ, 48, 24, e => e.Alive && e.Code == Scarab).Length != 0) continue;

            var origin = entity.Pos.AsBlockPos;
            for (int attempt = 0; attempt < 30; attempt++)
            {
                var log = origin.AddCopy(random.Next(-27, 28), random.Next(1, 7), random.Next(-27, 28));
                if (!blocks.IsValidPos(log) || blocks.GetChunkAtBlockPos(log) == null ||
                    blocks.GetBlock(log).Code?.Path.StartsWith("log-", StringComparison.Ordinal) != true) continue;
                var face = BlockFacing.HORIZONTALS[random.Next(4)];
                var at = log.AddCopy(face);
                if (!IsDryPerch(blocks, at)) continue;
                var scarab = api.World.ClassRegistry.CreateEntity(type);
                scarab.Pos.SetPos(at.X + .5, at.Y + .25, at.Z + .5);
                scarab.Pos.Dimension = at.dimension;
                scarab.Pos.Yaw = MathF.Atan2(-face.Normali.X, -face.Normali.Z);
                api.World.SpawnEntity(scarab);
                break;
            }
        }
    }

    private static bool IsDryPerch(IBlockAccessor blocks, BlockPos at) =>
        at.Y >= 0 && at.Y < blocks.MapSizeY && blocks.IsValidPos(at) &&
        blocks.GetChunkAtBlockPos(at) != null &&
        blocks.GetBlock(at, BlockLayersAccess.Solid).Id == 0 &&
        blocks.GetBlock(at, BlockLayersAccess.Fluid).Id == 0;
}

public sealed class EntityRedScarab : EntityAgent
{
    private EntityPlayer? target;
    private float tick;
    private float pursuit;
    private bool flying;
    private float cooldown;
    public override bool ApplyGravity => !Alive;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (!Alive) return;
        if (World.Side == EnumAppSide.Client)
        {
            RenderColor = ColorUtil.ToRgba(255, 202, 43, 35);
            return;
        }

        if (!WatchedAttributes.HasAttribute("perchX"))
        {
            WatchedAttributes.SetDouble("perchX", Pos.X);
            WatchedAttributes.SetDouble("perchY", Pos.Y);
            WatchedAttributes.SetDouble("perchZ", Pos.Z);
        }

        cooldown -= dt;
        tick += dt;
        if (tick >= .3f)
        {
            tick = 0;
            if (target == null && cooldown <= 0)
            {
                target = World.AllOnlinePlayers
                    .Where(p => p.WorldData.CurrentGameMode == EnumGameMode.Survival && p.Entity is { Alive: true } &&
                        p.Entity.Pos.Dimension == Pos.Dimension && p.Entity.Pos.SquareDistanceTo(Pos) < 64 &&
                        ResoluteGuardians.ClearLine(this, p.Entity))
                    .MinBy(p => p.Entity.Pos.SquareDistanceTo(Pos))?.Entity;
                if (target != null) pursuit = 7;
            }
        }

        pursuit -= dt;
        if (target != null && (!target.Alive || target.Pos.Dimension != Pos.Dimension || pursuit <= 0 ||
            target.Player is not IServerPlayer { ConnectionState: EnumClientState.Playing } player ||
            player.WorldData.CurrentGameMode != EnumGameMode.Survival))
        {
            target = null;
            cooldown = 4;
        }

        var perch = new Vec3d(WatchedAttributes.GetDouble("perchX"), WatchedAttributes.GetDouble("perchY"), WatchedAttributes.GetDouble("perchZ"));
        var goal = target == null ? perch : new Vec3d(target.Pos.X, target.Pos.Y + 1, target.Pos.Z);
        var delta = goal - new Vec3d(Pos.X, Pos.Y, Pos.Z);
        double length = delta.Length();
        if (target != null && length < 1.05 && ResoluteGuardians.ClearLine(this, target))
        {
            target.ReceiveDamage(new DamageSource { Source = EnumDamageSource.Entity, SourceEntity = this, Type = EnumDamageType.PiercingAttack }, 2);
            target = null;
            cooldown = 4;
            return;
        }
        if (length < .04)
        {
            if (flying) AnimManager.StopAnimation("fly");
            flying = false;
            return;
        }
        var step = delta * (Math.Min(length, dt * (target == null ? 3 : 7)) / length);
        var next = Pos.XYZ + step;
        if (World.CollisionTester.IsColliding(World.BlockAccessor, CollisionBox, next, false))
        {
            // Climb past a low obstruction before trying to close on the player again.
            next = Pos.XYZ.AddCopy(0, dt * 2, 0);
            if (target == null || World.CollisionTester.IsColliding(World.BlockAccessor, CollisionBox, next, false)) return;
        }
        if (!flying) AnimManager.StartAnimation("fly");
        flying = true;
        Pos.SetPosWithDimension(next);
        if (Math.Abs(delta.X) + Math.Abs(delta.Z) > .05)
            Pos.Yaw = (float)Math.Atan2(-delta.X, -delta.Z);
    }
}

public sealed class EntityShroomlord : EntityAgent
{
    private Entity? heldSod;
    private float untilMeal = 4;
    private float holding;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server) return;
        if (!Alive)
        {
            heldSod = null;
            return;
        }

        if (heldSod != null)
        {
            var sod = heldSod;
            if (!sod.Alive || sod.Pos.Dimension != Pos.Dimension)
            {
                heldSod = null;
                return;
            }

            var hand = Pos.AheadCopy(.55);
            sod.Pos.SetPos(hand.X, Pos.Y + 1.15, hand.Z);
            sod.Pos.Motion.Set(0, 0, 0);
            holding -= dt;
            if (holding > 0) return;

            heldSod = null;
            sod.Die(EnumDespawnReason.Expire);
            if (GetBehavior<EntityBehaviorHealth>() is { } hp)
                hp.Health = Math.Min(hp.MaxHealth, hp.Health + 5);
            return;
        }

        untilMeal -= dt;
        if (untilMeal > 0) return;
        untilMeal = 3 + World.Rand.NextSingle() * 6;
        if (GetBehavior<EntityBehaviorHealth>() is not { } health || health.Health >= health.MaxHealth ||
            !World.AllOnlinePlayers.Any(p => p.WorldData.CurrentGameMode == EnumGameMode.Survival &&
                p.Entity is { Alive: true } && p.Entity.Pos.Dimension == Pos.Dimension &&
                p.Entity.Pos.SquareDistanceTo(Pos) < 16 * 16) || World.Rand.Next(2) != 0) return;

        heldSod = World.GetEntitiesAround(Pos.XYZ, 2.75f, 2, e =>
            e.Alive && e.Pos.Dimension == Pos.Dimension && e.Code == FactionCreatures.Sod &&
            ResoluteGuardians.ClearLine(this, e)).MinBy(e => e.Pos.SquareDistanceTo(Pos));
        if (heldSod == null) return;
        holding = .85f;
        AnimManager.StartAnimation("eat");
    }
}

internal sealed class ShroomlordHud : HudElement
{
    public ShroomlordHud(ICoreClientAPI api) : base(api)
    {
        var panel = ElementBounds.Fixed(0, 66, 294, 44).WithAlignment(EnumDialogArea.CenterTop);
        SingleComposer = api.Gui.CreateCompo("retrotale-shroomlord", panel)
            .AddShadedDialogBG(ElementBounds.Fixed(0, 0, 294, 44), false)
            .AddStaticText("Shroomlord", CairoFont.WhiteSmallText(), ElementBounds.Fixed(12, 3, 270, 21))
            .AddStatbar(ElementBounds.Fixed(12, 27, 270, 8), [.54, .18, .65, 1], false, "health")
            .Compose();
    }

    public void Refresh()
    {
        var viewer = capi.World.Player?.Entity;
        var boss = viewer == null ? null : capi.World.GetEntitiesAround(viewer.Pos.XYZ, 36, 20, e =>
            e.Alive && e.Code == FactionCreatures.Shroomlord && e.Pos.Dimension == viewer.Pos.Dimension)
            .MinBy(e => e.Pos.SquareDistanceTo(viewer.Pos));
        if (boss?.WatchedAttributes.GetTreeAttribute("health") is not { } health)
        {
            if (IsOpened()) TryClose();
            return;
        }
        SingleComposer.GetStatbar("health").SetValues(health.GetFloat("currenthealth"), 0, health.GetFloat("maxhealth"));
        if (!IsOpened()) TryOpen(false);
    }

    public override bool ShouldReceiveKeyboardEvents() => false;
    public override bool ShouldReceiveMouseEvents() => false;
}
