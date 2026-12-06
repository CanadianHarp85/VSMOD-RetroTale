using RetroTale.Core;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace RetroTale;

public sealed class DynamicPlatform : Block
{
    internal const string Family = "dynamictransplanar-";
    private static readonly (int X, int Z, string Part)[] Parts =
        [(0, 0, "nw"), (1, 0, "ne"), (0, 1, "sw"), (1, 1, "se")];
    private static readonly HashSet<(IWorldAccessor World, int X, int Y, int Z, int Dimension)> Removing = new();

    private string Part => Variant["part"];
    private BlockPos Anchor(BlockPos at)
    {
        var part = Parts.First(p => p.Part == Part);
        return new BlockPos(at.X - part.X, at.Y, at.Z - part.Z, at.dimension);
    }

    private static BlockPos At(BlockPos at, int x, int z) => new(at.X + x, at.Y, at.Z + z, at.dimension);
    internal FocusEntity? GetFocus(IBlockAccessor acc, BlockPos at) => acc.GetBlockEntity(Anchor(at)) as FocusEntity;
    private static AssetLocation CodeFor(string part) => new("retrotale", Family + part);

    internal static bool IsComplete(IBlockAccessor acc, BlockPos anchor) =>
        Parts.All(p => acc.GetBlock(At(anchor, p.X, p.Z)).Code == CodeFor(p.Part));

    public override bool TryPlaceBlock(IWorldAccessor world, IPlayer byPlayer, ItemStack stack, BlockSelection selection,
        ref string failureCode)
    {
        var acc = world.BlockAccessor;
        if (Part != "nw" || selection.Position.dimension != 0) return false;
        foreach (var part in Parts)
        {
            var pos = At(selection.Position, part.X, part.Z);
            var block = world.GetBlock(CodeFor(part.Part));
            var select = selection.Clone();
            select.Position = pos;
            if (!acc.IsValidPos(pos) || block == null || !acc.GetBlock(pos).IsReplacableBy(block) ||
                !world.Claims.TryAccess(byPlayer, pos, EnumBlockAccessFlags.BuildOrBreak) ||
                !block.CanPlaceBlock(world, byPlayer, select, ref failureCode))
            {
                failureCode ??= "notenoughspace";
                return false;
            }
        }
        return base.TryPlaceBlock(world, byPlayer, stack, selection, ref failureCode);
    }

    public override bool DoPlaceBlock(IWorldAccessor world, IPlayer byPlayer, BlockSelection selection, ItemStack stack)
    {
        if (!base.DoPlaceBlock(world, byPlayer, selection, stack)) return false;
        // The client receives server-side placeholder updates; never generate a second anchor.
        if (world.Side == EnumAppSide.Server)
            foreach (var part in Parts.Skip(1))
                world.BlockAccessor.SetBlock(world.GetBlock(CodeFor(part.Part))!.Id, At(selection.Position, part.X, part.Z));
        return true;
    }

    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer player, BlockSelection selection)
    {
        if (world.Side == EnumAppSide.Server &&
            world.Claims.TryAccess(player, selection.Position, EnumBlockAccessFlags.Use))
            GetFocus(world.BlockAccessor, selection.Position)?.Interact(player);
        return true;
    }

    public override string GetPlacedBlockInfo(IWorldAccessor world, BlockPos pos, IPlayer player) =>
        base.GetPlacedBlockInfo(world, Anchor(pos), player);

    public override ItemStack OnPickBlock(IWorldAccessor world, BlockPos pos) => new(world.GetBlock(CodeFor("nw")));

    public override void OnBlockBroken(IWorldAccessor world, BlockPos pos, IPlayer? player, float dropQuantityMultiplier = 1)
    {
        var anchor = Anchor(pos);
        if (world.Side == EnumAppSide.Server && player != null && !Parts.All(p =>
            world.Claims.TryAccess(player, At(anchor, p.X, p.Z), EnumBlockAccessFlags.BuildOrBreak))) return;
        if (Part == "nw") { base.OnBlockBroken(world, pos, player!, dropQuantityMultiplier); return; }
        if (world.Side == EnumAppSide.Server && world.BlockAccessor.GetBlock(anchor) is DynamicPlatform control &&
            control.Part == "nw")
            control.OnBlockBroken(world, anchor, player, dropQuantityMultiplier);
    }

    public override void OnBlockRemoved(IWorldAccessor world, BlockPos pos)
    {
        base.OnBlockRemoved(world, pos);
        if (world.Side != EnumAppSide.Server) return;
        var anchor = Anchor(pos);
        var key = (world, anchor.X, anchor.Y, anchor.Z, anchor.dimension);
        if (!Removing.Add(key)) return;
        try
        {
            foreach (var p in Parts)
            {
                var at = At(anchor, p.X, p.Z);
                if ((at.X != pos.X || at.Z != pos.Z) && world.BlockAccessor.GetBlock(at).Code == CodeFor(p.Part))
                    world.BlockAccessor.SetBlock(0, at);
            }
        }
        finally { Removing.Remove(key); }
    }
}
