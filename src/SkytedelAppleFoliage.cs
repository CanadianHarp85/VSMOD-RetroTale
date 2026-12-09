using Vintagestory.API.Common;

namespace RetroTale;

public sealed class SkytedelAppleFoliage : Block
{
    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer player, BlockSelection selection)
    {
        if (selection == null) return false;
        if (world.Side == EnumAppSide.Client) return true;
        var pos = selection.Position;
        if (world.BlockAccessor.GetBlock(pos).Id != Id ||
            !world.Claims.TryAccess(player, pos, EnumBlockAccessFlags.BuildOrBreak)) return false;
        var apple = world.GetItem(new AssetLocation("game:fruit-redapple"));
        var leaves = world.GetBlock(new AssetLocation("game:leaves-grown-oak"));
        if (apple == null || leaves == null) return false;
        world.BlockAccessor.SetBlock(leaves.Id, pos);
        var stack = new ItemStack(apple, world.Rand.Next(1, 4));
        player.InventoryManager.TryGiveItemstack(stack, true);
        if (stack.StackSize > 0) world.SpawnItemEntity(stack, pos.ToVec3d().Add(.5, .5, .5));
        return true;
    }
}
