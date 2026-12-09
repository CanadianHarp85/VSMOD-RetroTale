using System.Text;
using System.Text.Json;
using Vintagestory.API.Config;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace RetroTale;

public sealed class Directive : Item
{
    internal const string CraftedCode = "retrotale:apportationdirective";
    internal const string CreativeCode = "retrotale:apportationdirective-township";
    internal const string TownshipId = "forgotten-township";
    private const string PayloadKey = "retrotaleDirective";
    private const string CreativeKey = "retrotaleCreativeDestination";

    internal static void PopulateCreative(IWorldAccessor world, DestinationCatalog catalog)
    {
        var item = world.GetItem(new AssetLocation(CraftedCode))
            ?? throw new InvalidOperationException("RetroTale apportation directive is missing.");
        item.CreativeInventoryStacks = [new CreativeTabAndStackList
        {
            Tabs = ["almostmods"],
            Stacks = catalog.Implemented.Where(destination => destination.Id != TownshipId &&
                catalog.SampleFocus(destination) != null).Select(destination => new JsonItemStack
            {
                Type = EnumItemClass.Item,
                Code = item.Code,
                StackSize = 1,
                Attributes = JsonObject.FromJson(JsonSerializer.Serialize(new Dictionary<string, string>
                    { [CreativeKey] = destination.Id }))
            }).ToArray()
        }];
        foreach (var sample in item.CreativeInventoryStacks[0].Stacks)
            if (!sample.Resolve(world, "RetroTale creative directive", item.Code))
                throw new InvalidOperationException("Could not resolve a RetroTale creative directive.");
    }

    internal static ItemStack? Inscribe(IWorldAccessor world, IReadOnlyList<ItemStack> focus, string destination)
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
        payload.SetString("destination", destination);
        payload["contents"] = contents;
        stack.Attributes[PayloadKey] = payload;
        return stack;
    }

    internal static List<ItemStack>? Read(IWorldAccessor world, ItemStack scroll, DestinationCatalog catalog, out string? destination)
    {
        destination = null;
        if (scroll.StackSize != 1 || scroll.Item is not Directive) return null;

        var result = new List<ItemStack>(16);
        if (scroll.Collectible.Code.ToString() == CreativeCode)
        {
            destination = TownshipId;
            if (world.GetBlock(new AssetLocation("game:cobblestone-granite")) is not { } cobble ||
                world.GetItem(new AssetLocation("game:clay-blue")) is not { } clay ||
                world.GetItem(new AssetLocation("game:flaxfibers")) is not { } flax) return null;
            for (int i = 0; i < 16; i++)
                result.Add(i < 8 ? new ItemStack(cobble) : i < 12 ? new ItemStack(clay) : new ItemStack(flax));
            return result;
        }

        if (scroll.Attributes.GetString(CreativeKey) is { } creative &&
            catalog.Get(creative) is { Implemented: true } definition)
        {
            destination = creative;
            return catalog.SampleFocus(definition);
        }
        if (scroll.Collectible.Code.ToString() != CraftedCode ||
            scroll.Attributes.GetTreeAttribute(PayloadKey) is not { } payload ||
            payload.GetInt("version") != 1 || payload.GetString("destination") is not { } id ||
            catalog.Get(id) is not { Implemented: true } ||
            payload.GetTreeAttribute("contents") is not { Count: 16 } contents) return null;
        destination = id;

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
        description.AppendLine(Lang.Get("retrotale:notice-directive-use"));
    }

    public override string GetHeldItemName(ItemStack stack)
    {
        if (Code.ToString() == CreativeCode) return base.GetHeldItemName(stack);
        var destination = stack.Attributes.GetString(CreativeKey) ??
            stack.Attributes.GetTreeAttribute(PayloadKey)?.GetString("destination");
        var catalog = api?.ModLoader.GetModSystem<RetroSystem>()?.Destinations;
        return destination != null && catalog?.Get(destination) is { } definition
            ? Lang.Get("retrotale:directive-named", definition.Name) : base.GetHeldItemName(stack);
    }
}
