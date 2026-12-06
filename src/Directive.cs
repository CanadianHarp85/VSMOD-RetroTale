using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace RetroTale;

public sealed class Directive : Item
{
    internal const string CraftedCode = "retrotale:apportationdirective";
    internal const string CreativeCode = "retrotale:apportationdirective-township";
    internal const string TownshipId = "forgotten-township";
    private const string PayloadKey = "retrotaleDirective";

    internal static ItemStack? Inscribe(IWorldAccessor world, IReadOnlyList<ItemStack> focus)
    {
        if (focus.Count != 16 || focus.Any(s => s.StackSize != 1) ||
            world.GetItem(new AssetLocation(CraftedCode)) is not { } item) return null;

        var stack = new ItemStack(item);
        var payload = new TreeAttribute();
        var contents = new TreeAttribute();
        for (int i = 0; i < focus.Count; i++)
        {
            var source = focus[i];
            var entry = new TreeAttribute();
            entry.SetString("code", source.Collectible.Code.ToString());
            entry.SetBool("block", source.Class == EnumItemClass.Block);
            entry["attributes"] = source.Attributes.Clone();
            contents[i.ToString()] = entry;
        }
        payload.SetInt("version", 1);
        payload.SetString("destination", TownshipId);
        payload["contents"] = contents;
        stack.Attributes[PayloadKey] = payload;
        return stack;
    }

    internal static List<ItemStack>? Read(IWorldAccessor world, ItemStack scroll)
    {
        if (scroll.StackSize != 1 || scroll.Item is not Directive) return null;

        var result = new List<ItemStack>(16);
        if (scroll.Collectible.Code.ToString() == CreativeCode)
        {
            if (world.GetBlock(new AssetLocation("game:cobblestone-granite")) is not { } cobble ||
                world.GetItem(new AssetLocation("game:clay-blue")) is not { } clay ||
                world.GetItem(new AssetLocation("game:flaxfibers")) is not { } flax) return null;
            for (int i = 0; i < 16; i++)
                result.Add(i < 8 ? new ItemStack(cobble) : i < 12 ? new ItemStack(clay) : new ItemStack(flax));
            return result;
        }

        if (scroll.Collectible.Code.ToString() != CraftedCode ||
            scroll.Attributes.GetTreeAttribute(PayloadKey) is not { } payload ||
            payload.GetInt("version") != 1 || payload.GetString("destination") != TownshipId ||
            payload.GetTreeAttribute("contents") is not { Count: 16 } contents) return null;

        for (int i = 0; i < 16; i++)
        {
            if (contents.GetTreeAttribute(i.ToString()) is not { } entry ||
                entry.GetString("code") is not { Length: > 0 } code ||
                entry.GetTreeAttribute("attributes") is not { } attributes) return null;
            var asset = new AssetLocation(code);
            CollectibleObject? collectible = entry.GetBool("block") ? world.GetBlock(asset) : world.GetItem(asset);
            if (collectible == null) return null;
            result.Add(new ItemStack(collectible) { Attributes = attributes.Clone() });
        }
        return result;
    }

    public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder description, IWorldAccessor world, bool withDebugInfo)
    {
        base.GetHeldItemInfo(inSlot, description, world, withDebugInfo);
        if (Code.ToString() == CreativeCode ||
            inSlot.Itemstack?.Attributes.GetTreeAttribute(PayloadKey)?.GetString("destination") == TownshipId)
            description.AppendLine("Forgotten Township");
        description.AppendLine("Single-use. Right-click an empty operational Dynamic Transplanar to restore its focus.");
    }
}
