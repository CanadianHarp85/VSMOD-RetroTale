using System.Text;
using RetroTale.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;

namespace RetroTale;

public sealed class Platform : Block
{
    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer player, BlockSelection selection)
    {
        if (world.Side == EnumAppSide.Server && world.BlockAccessor.GetBlockEntity(selection.Position) is FocusEntity focus)
            focus.Interact(player);
        return true;
    }
}

public sealed class FocusEntity : BlockEntity
{
    private List<ItemStack> items = new(TransplanarState.ChannelCount);
    internal long Deadline { get; private set; }
    internal Guid Session { get; private set; } = Guid.NewGuid();
    internal bool Matched => items.Count == 16 &&
        items.Count(i => Is(i, "cobblestone-", true)) == 8 &&
        items.Count(i => Is(i, "clay-", false)) == 4 &&
        items.Count(i => i.Collectible.Code == new AssetLocation("game", "flaxfibers")) == 4;

    private static bool Is(ItemStack stack, string prefix, bool block) =>
        (stack.Class == EnumItemClass.Block) == block &&
        stack.Collectible.Code.Domain == "game" && stack.Collectible.Code.Path.StartsWith(prefix, StringComparison.Ordinal);

    public override void Initialize(ICoreAPI api)
    {
        base.Initialize(api);
        if (api.Side == EnumAppSide.Server) RegisterGameTickListener(_ =>
        {
            Expire(RetroSystem.Now);
            if (!Matched && Deadline == 0) return;
            var a = new Vec3d(Pos.X + .12, Pos.InternalY + 1.02, Pos.Z + .12);
            Api.World.SpawnParticles(4, ColorUtil.ToRgba(255, 0x66, 0x9c, 0x57), a, a.Clone().Add(.76, .1, .76),
                new Vec3f(-.1f, .1f, -.1f), new Vec3f(.1f, .45f, .1f), .7f, 0, .12f);
        }, 400);
    }

    internal void Interact(IPlayer player)
    {
        Expire(RetroSystem.Now);
        if (Deadline != 0 || !Api.World.Claims.TryAccess(player, Pos, EnumBlockAccessFlags.Use)) return;
        var slot = player.InventoryManager.ActiveHotbarSlot;
        bool wasMatched = Matched;
        if (!slot.Empty && items.Count < 16)
        {
            items.Add(slot.TakeOut(1));
            slot.MarkDirty();
        }
        else if (slot.Empty && player.Entity.Controls.Sneak && items.Count > 0)
        {
            var stack = items[^1];
            if (!player.InventoryManager.TryGiveItemstack(stack, true)) return;
            items.RemoveAt(items.Count - 1);
        }
        else return;
        Session = Guid.NewGuid();
        MarkDirty();
        if (!wasMatched && Matched)
            Api.World.PlaySoundAt(new AssetLocation("game", "sounds/effect/translocate-active"), Pos.X + .5, Pos.InternalY + 1, Pos.Z + .5, null, false, 18);
    }

    internal List<ItemStack> Open(long deadline)
    {
        var consumed = items;
        items = new(TransplanarState.ChannelCount);
        Deadline = deadline;
        return consumed;
    }

    internal void Cancel(List<ItemStack> consumed)
    {
        items = consumed;
        Deadline = 0;
        MarkDirty();
    }
    internal void Expire(long now)
    {
        if (Deadline == 0 || Deadline > now) return;
        Deadline = 0;
        Session = Guid.NewGuid();
        MarkDirty();
    }

    public override void GetBlockInfo(IPlayer forPlayer, StringBuilder text)
    {
        base.GetBlockInfo(forPlayer, text);
        text.AppendLine($"Focus: {items.Count}/16");
        if (Matched || Deadline > RetroSystem.Now) text.AppendLine("Forgotten Township");
    }

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        tree.SetLong("deadline", Deadline);
        var focus = new TreeAttribute();
        for (var i = 0; i < items.Count; i++) focus.SetItemstack(i.ToString(), items[i]);
        tree["focus"] = focus;
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor world)
    {
        base.FromTreeAttributes(tree, world);
        Deadline = tree.GetLong("deadline");
        items.Clear();
        if (tree.GetTreeAttribute("focus") is not { } focus) return;
        for (var i = 0; i < 16; i++)
            if (focus.GetItemstack(i.ToString()) is { } stack && stack.ResolveBlockOrItem(world)) items.Add(stack);
    }

    public override void OnBlockBroken(IPlayer byPlayer = null!)
    {
        if (Api.Side == EnumAppSide.Server)
            foreach (var item in items) Api.World.SpawnItemEntity(item, Pos.ToVec3d().Add(.5, .5, .5));
        items.Clear();
        base.OnBlockBroken(byPlayer);
    }
}
