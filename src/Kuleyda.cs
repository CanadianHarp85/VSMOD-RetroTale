using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.Essentials;
using Vintagestory.GameContent;

namespace RetroTale;

public sealed class EntityKuleyda : EntityAgent
{
    private WaypointsTraverser? escape;
    private float reconsider;
    private LankbugHunt? hunt;
    private bool canHunt = true;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server || !Alive) return;
        escape?.OnGameTick(dt);
        (hunt ??= new LankbugHunt(this, 12, .055f)).Update(dt, canHunt && escape == null);
        reconsider -= dt;
        if (reconsider > 0) return;
        reconsider = .35f;

        var feet = Pos.AsBlockPos;
        var fire = FindFire(feet);
        canHunt = fire == null;
        if (fire == null || escape != null) return;
        hunt.Stop();
        double away = Math.Atan2(feet.Z - fire.Z, feet.X - fire.X);
        foreach (double offset in new[] { 0d, .8, -.8, 1.6, -1.6 })
        {
            var candidate = feet.AddCopy((int)Math.Round(5 * Math.Cos(away + offset)), 0,
                (int)Math.Round(5 * Math.Sin(away + offset)));
            if (!World.BlockAccessor.GetBlock(candidate.DownCopy()).SideSolid[BlockFacing.UP.Index] ||
                World.BlockAccessor.GetBlock(candidate).Id != 0 || FindFire(candidate) != null) continue;

            GetBehavior<EntityBehaviorTaskAI>()?.TaskManager.StopTasks();
            escape = new WaypointsTraverser(this, EnumAICreatureType.LandCreature);
            if (escape.NavigateTo_Async(new Vec3d(candidate.X + .5, candidate.InternalY, candidate.Z + .5),
                .05f, .8f, StopEscape, StopEscape, StopEscape, 500))
                AnimManager.StartAnimation("run");
            else StopEscape();
            return;
        }
    }

    private BlockPos? FindFire(BlockPos position)
    {
        for (int radius = 0; radius <= 2; radius++)
        for (int x = -radius; x <= radius; x++)
        for (int z = -radius; z <= radius; z++)
        {
            if (Math.Max(Math.Abs(x), Math.Abs(z)) != radius) continue;
            for (int y = -1; y <= 1; y++)
            {
                var nearby = position.AddCopy(x, y, z);
                var accessor = World.BlockAccessor;
                if (accessor.GetBlock(nearby).BlockMaterial == EnumBlockMaterial.Fire ||
                    accessor.GetBlock(nearby, BlockLayersAccess.Fluid).Code.Path.StartsWith("lava", StringComparison.Ordinal))
                    return nearby;
            }
        }
        return null;
    }

    private void StopEscape()
    {
        var walker = escape;
        escape = null;
        walker?.Stop();
        AnimManager.StopAnimation("run");
    }

    public override void OnEntityDespawn(EntityDespawnData despawn)
    {
        if (escape != null) StopEscape();
        hunt?.Stop();
        base.OnEntityDespawn(despawn);
    }
}
