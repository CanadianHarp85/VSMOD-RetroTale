using System.Collections.Concurrent;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace RetroTale;

public sealed class CrumblyFloor : Block
{
    private static readonly AssetLocation Collapse = new("game:sounds/block/rock-break-pickaxe");
    private readonly ConcurrentDictionary<BlockPos, byte> primed = new();

    public override void OnEntityCollide(IWorldAccessor world, Entity entity, BlockPos pos,
        BlockFacing facing, Vec3d collideSpeed, bool isImpact)
    {
        base.OnEntityCollide(world, entity, pos, facing, collideSpeed, isImpact);
        if (world.Side != EnumAppSide.Server || facing != BlockFacing.UP ||
            entity is not EntityPlayer { Alive: true, Teleporting: false }) return;
        var trapped = pos.Copy();
        if (!primed.TryAdd(trapped, 0)) return;
        world.Api.Event.EnqueueMainThreadTask(() =>
        {
            world.PlaySoundAt(Collapse, trapped.X + .5, trapped.InternalY + 1, trapped.Z + .5, null, false, 14, .55f);
            world.Api.Event.RegisterCallback(elapsed =>
            {
                primed.TryRemove(trapped, out _);
                if (world.BlockAccessor.GetBlock(trapped).Id == Id)
                    world.BlockAccessor.SetBlock(0, trapped);
            }, 480);
        }, "retrotale-crumbling-floor");
    }
}
