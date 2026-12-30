using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace RetroTale;

/// <summary>A slow tree-like haunt. The Eidolon's first-fight sweep is its melee task; this class adds the Soulsuck.</summary>
public sealed class EntityPonder : EntityAgent
{
    private const float Reach = 20;
    private static readonly AssetLocation InhaleSound = new("game:sounds/effect/tempstab-drain");
    private float cooldown = 5;
    private float inhaling;
    private Soulsuck? power;

    // The game registers the Eidolon's sweep only once an Eidolon exists.
    static EntityPonder() => System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(EntityEidolon).TypeHandle);

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server) return;
        power ??= Api.ModLoader.GetModSystem<Soulsuck>();
        if (!Alive)
        {
            if (inhaling > 0) Stop();
            return;
        }
        if (inhaling > 0)
        {
            inhaling -= dt;
            Pos.Motion.X = Pos.Motion.Z = 0;
            Controls.StopAllMovement();
            // It lets go once somebody is close enough to be struck.
            if (inhaling <= 0 || Nearest(3) != null) Stop();
            return;
        }
        cooldown -= dt;
        if (cooldown > 0) return;
        cooldown = 1;
        if (Nearest(4.5f) != null || Nearest(Reach) is not { } prey || !ResoluteGuardians.ClearLine(this, prey)) return;
        inhaling = 5;
        GetBehavior<EntityBehaviorTaskAI>()?.TaskManager.StopTasks();
        Pos.Yaw = (float)Math.Atan2(prey.Pos.X - Pos.X, prey.Pos.Z - Pos.Z);
        AnimManager.StartAnimation("inhale");
        World.PlaySoundAt(InhaleSound, this, null, false, 32, .9f);
        power.Set(this, Reach);
    }

    private Entity? Nearest(float range) => World.GetNearestEntity(Pos.XYZ, range, 8, entity =>
        entity is EntityPlayer { Alive: true, Teleporting: false } player && player.Pos.Dimension == Pos.Dimension &&
        player.Player?.WorldData.CurrentGameMode is EnumGameMode.Survival or EnumGameMode.Guest);

    private void Stop()
    {
        inhaling = 0;
        cooldown = 9;
        AnimManager.StopAnimation("inhale");
        power?.Set(this, 0);
    }

    public override void OnEntityDespawn(EntityDespawnData despawn)
    {
        power?.Set(this, 0);
        base.OnEntityDespawn(despawn);
    }
}
