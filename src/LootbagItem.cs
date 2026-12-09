using System.Globalization;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;

namespace RetroTale;

public sealed class LootbagItem : Item
{
    internal const int Columns = 12;
    internal const int LootbagCapacity = 24;
    internal const int BloatbagCapacity = 720;
    internal const string ContentsKey = "retrotaleLootbag";
    internal const string TimeKey = "retrotaleLootbagTime";
    internal const string LastKey = "retrotaleLootbagLast";
    internal const string OutsideKey = "retrotaleLootbagOutside";
    internal const long Lifetime = 600000;

    internal static int Capacity(ItemStack bag) => bag.Collectible.Code.Path == "bloatbag"
        ? BloatbagCapacity : LootbagCapacity;

    internal static TreeAttribute? Contents(ItemStack bag) =>
        bag.Attributes.GetTreeAttribute(ContentsKey) as TreeAttribute;

    internal static ItemStack? At(ItemStack bag, int index, IWorldAccessor world)
    {
        var stack = Contents(bag)?.GetItemstack(Index(index));
        stack?.ResolveBlockOrItem(world);
        return stack;
    }

    internal static void Set(ItemStack bag, int index, ItemStack? stack)
    {
        var contents = Contents(bag);
        if (stack is { StackSize: > 0 })
        {
            if (contents == null)
            {
                contents = new TreeAttribute();
                bag.Attributes[ContentsKey] = contents;
            }
            contents.SetItemstack(Index(index), stack);
        }
        else contents?.RemoveAttribute(Index(index));
        if (contents?.Count == 0)
        {
            bag.Attributes.RemoveAttribute(ContentsKey);
            bag.Attributes.RemoveAttribute(TimeKey);
            bag.Attributes.RemoveAttribute(LastKey);
            bag.Attributes.RemoveAttribute(OutsideKey);
        }
    }

    private static string Index(int i) => i.ToString(CultureInfo.InvariantCulture);

    public override void OnHeldInteractStart(ItemSlot slot, EntityAgent entity, BlockSelection blockSel,
        EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handling)
    {
        if (entity is not EntityPlayer player || player.ActiveHandItemSlot != slot || player.Player == null) return;
        handling = EnumHandHandling.PreventDefault;
        if (firstEvent && api.Side == EnumAppSide.Client)
            api.ModLoader.GetModSystem<LootbagSystem>().Open();
    }
}
