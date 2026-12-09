using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;

namespace RetroTale;

public sealed class EternityStone : Block
{
    public override void OnBlockBroken(IWorldAccessor world, BlockPos pos, IPlayer? byPlayer,
        float dropQuantityMultiplier = 1)
    {
        if (byPlayer?.WorldData.CurrentGameMode == EnumGameMode.Creative)
            base.OnBlockBroken(world, pos, byPlayer, dropQuantityMultiplier);
    }

    public override void OnBlockExploded(IWorldAccessor world, BlockPos pos, BlockPos center,
        EnumBlastType blastType, string? blastSource = null) { }
}

public sealed class QuinceLeaves : Block
{
    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer player, BlockSelection selection)
    {
        if (selection == null || Variant["stage"] != "ripe") return false;
        if (world.Side == EnumAppSide.Client) return true;
        var pos = selection.Position;
        if (world.BlockAccessor.GetBlock(pos).Id != Id ||
            !world.Claims.TryAccess(player, pos, EnumBlockAccessFlags.BuildOrBreak)) return false;
        var fruit = world.GetItem(new AssetLocation("retrotale:resolutequince"));
        var seed = world.GetBlock(new AssetLocation("retrotale:resolutequince-seed"));
        var bare = world.GetBlock(new AssetLocation("retrotale:resolutequince-leaves-bare"));
        if (fruit == null || bare == null || seed == null) return false;
        world.BlockAccessor.SetBlock(bare.Id, pos);
        Give(new ItemStack(fruit, 2));
        if (world.Rand.Next(3) == 0) Give(new ItemStack(seed));
        return true;

        void Give(ItemStack stack)
        {
            player.InventoryManager.TryGiveItemstack(stack, true);
            if (stack.StackSize > 0) world.SpawnItemEntity(stack, pos.ToVec3d().Add(.5, .5, .5));
        }
    }
}

public sealed class QuinceSeed : Block
{
    public override bool TryPlaceBlock(IWorldAccessor world, IPlayer player, ItemStack stack,
        BlockSelection selection, ref string failureCode)
    {
        if (world.BlockAccessor.GetBlock(selection.Position.DownCopy()).BlockMaterial != EnumBlockMaterial.Soil)
        {
            failureCode = "requirefertileground";
            return false;
        }
        if (!base.TryPlaceBlock(world, player, stack, selection, ref failureCode)) return false;
        if (world.Side == EnumAppSide.Server)
            world.Api.ModLoader.GetModSystem<ResoluteGuardians>().Anger(player);
        return true;
    }
}

public sealed class QuinceSapling : BlockEntity
{
    private double ready;

    public override void Initialize(ICoreAPI api)
    {
        base.Initialize(api);
        if (api.Side != EnumAppSide.Server) return;
        if (ready <= 0)
        {
            ready = api.World.Calendar.TotalHours + 96;
            MarkDirty();
        }
        RegisterGameTickListener(Grow, 30000);
    }

    private void Grow(float dt)
    {
        var world = Api.World;
        if (world.Calendar.TotalHours < ready) return;
        var log = world.GetBlock(new AssetLocation("game:log-grown-oak-ud"));
        var leaves = world.GetBlock(new AssetLocation("retrotale:resolutequince-leaves-ripe"));
        if (log == null || leaves == null) return;
        var acc = world.BlockAccessor;
        if (acc.GetBlock(Pos.DownCopy()).BlockMaterial != EnumBlockMaterial.Soil) return;
        var tree = new List<(BlockPos Pos, int Id)>();
        for (int y = 1; y <= 5; y++)
        for (int x = -2; x <= 2; x++)
        for (int z = -2; z <= 2; z++)
        {
            bool trunk = x == 0 && z == 0 && y < 5;
            if (!trunk && (y < 3 || Math.Abs(x) + Math.Abs(z) > (y == 5 ? 1 : 3))) continue;
            var next = Pos.AddCopy(x, y, z);
            if (acc.GetChunkAtBlockPos(next) == null || acc.GetBlock(next).Id != 0 ||
                acc.GetBlock(next, BlockLayersAccess.Fluid).IsLiquid()) return;
            tree.Add((next, trunk ? log.Id : leaves.Id));
        }
        foreach (var (pos, id) in tree) acc.SetBlock(id, pos);
        acc.SetBlock(log.Id, Pos);
    }

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        tree.SetDouble("ready", ready);
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor world)
    {
        base.FromTreeAttributes(tree, world);
        ready = tree.GetDouble("ready");
    }
}
