using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace RetroTale;

internal static class MateraInputs
{
    internal const string Sanzu = "standresolute:enlightenedbottle-sanzu";

    internal static string? Repair(ItemStack item) => item.Collectible.Code.ToString() switch
    {
        "game:gear-temporal" when item.Class == EnumItemClass.Item => "temporal-gear",
        "game:metal-parts" when item.Class == EnumItemClass.Block => "metal-parts",
        "game:metal-scraps" when item.Class == EnumItemClass.Block => "metal-scrap",
        _ => null
    };

    internal static string? Solid(ItemStack item)
    {
        var code = item.Collectible.Code;
        string path = code.Path;
        if (code.Domain == "game")
        {
            if (path == "rot") return "rot";
            if (path.StartsWith("mushroom-", StringComparison.Ordinal) || path.StartsWith("mushroomside-", StringComparison.Ordinal))
                return "mushrooms";
            if (path.StartsWith("herb-", StringComparison.Ordinal) || path.StartsWith("flower-", StringComparison.Ordinal) ||
                path is "cattailtops" or "cattailroot" || path.StartsWith("cattail-", StringComparison.Ordinal))
                return "nature";
            if (item.Block == null) return null;
            if (path.StartsWith("soil-", StringComparison.Ordinal) || path.StartsWith("forestfloor-", StringComparison.Ordinal))
                return "soil";
        }

        if (item.Block is not { } block) return null;
        if (block.BlockMaterial is EnumBlockMaterial.Gravel or EnumBlockMaterial.Sand) return "gravel-sand";
        if (block.BlockMaterial != EnumBlockMaterial.Stone || block.CollisionBoxes is not { Length: 1 } boxes)
            return null;
        var box = boxes[0];
        return box.X1 == 0 && box.Y1 == 0 && box.Z1 == 0 && box.X2 == 1 && box.Y2 == 1 && box.Z2 == 1
            ? "stone" : null;
    }

    internal static bool TryWater(ItemStack container, int capacity, out ItemStack? changed, out int litres)
    {
        changed = null;
        litres = 0;
        if (capacity <= 0 || container.StackSize != 1 || container.Block is not BlockLiquidContainerBase block ||
            block.GetContent(container) is not { } content || content.Collectible.Code.ToString() != "game:waterportion" ||
            block.GetContentProps(container) is not { ItemsPerLitre: > 0 } properties) return false;
        int take = Math.Min(capacity, (int)Math.Floor(content.StackSize / properties.ItemsPerLitre));
        if (take <= 0) return false;
        changed = container.Clone();
        if (block.TryTakeLiquid(changed, take) is not { } removed || removed.StackSize != take * properties.ItemsPerLitre)
        {
            changed = null;
            return false;
        }
        litres = take;
        return true;
    }
}
