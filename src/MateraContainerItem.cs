using System.Text;
using RetroTale.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;

namespace RetroTale;

public sealed class MateraContainerItem : Item
{
    internal const string DormantCode = "retrotale:materacontainer-dormant";
    internal const string CompletedCode = "retrotale:materacontainer";
    private const string ProgressKey = "materaInfusion";

    internal static bool IsDormant(ItemStack? stack) =>
        stack?.StackSize == 1 && stack.Collectible.Code.ToString() == DormantCode;

    internal static MateraInfusion Read(ItemStack stack)
    {
        var tree = stack.Attributes.GetTreeAttribute(ProgressKey);
        return MateraInfusion.Restore(TransplanarState.MateraCategories.Select(key => tree?.GetInt(key) ?? 0).ToArray());
    }

    internal static ItemStack? Replacement(IWorldAccessor world) =>
        world.GetItem(new AssetLocation(CompletedCode)) is { } item ? new ItemStack(item) : null;

    internal static void Store(ItemStack stack, MateraInfusion progress)
    {
        var tree = new TreeAttribute();
        for (int i = 0; i < progress.Reserves.Count; i++)
            tree.SetInt(TransplanarState.MateraCategories[i], progress.Reserves[i]);
        stack.Attributes[ProgressKey] = tree;
    }

    public override void OnHeldInteractStart(ItemSlot slot, EntityAgent entity, BlockSelection blockSel,
        EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handling)
    {
        if (!IsDormant(slot.Itemstack)) return;
        handling = EnumHandHandling.PreventDefault;
        if (firstEvent && api.Side == EnumAppSide.Client)
            api.ModLoader.GetModSystem<MateraContainerSystem>().Open();
    }

    public override void OnGroundIdle(EntityItem entity)
    {
        if (api.Side == EnumAppSide.Server)
            api.ModLoader.GetModSystem<MateraContainerSystem>().QueueGroundTick(entity);
    }

    public override void GetHeldItemInfo(ItemSlot slot, StringBuilder description, IWorldAccessor world, bool debug)
    {
        base.GetHeldItemInfo(slot, description, world, debug);
        if (!IsDormant(slot.Itemstack))
        {
            description.AppendLine("Reusable. Right-click a repaired Dynamic Transplanar to replenish all Matera reserves.");
            return;
        }
        var progress = Read(slot.Itemstack!);
        description.AppendLine($"Infused categories: {progress.Completed}/{MateraInfusion.RequiredCategories}");
        description.AppendLine("Right-click to contribute Matera. Drop in water to infuse Water Matera.");
    }
}
