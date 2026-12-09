using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;

namespace RetroTale;

internal sealed class ArcticKingHarvest : IDisposable
{
    internal const string Marker = "retrotaleArcticKing";
    private const string Stocked = "retrotaleArcticKingStocked";
    private readonly Harmony patch = new("retrotale.arctic-king-harvest");

    internal ArcticKingHarvest()
    {
        var method = AccessTools.DeclaredMethod(typeof(EntityBehaviorHarvestable),
            nameof(EntityBehaviorHarvestable.GenerateDrops));
        patch.Patch(method, postfix: new HarmonyMethod(typeof(ArcticKingHarvest), nameof(StockTrophy)));
    }

    private static void StockTrophy(EntityBehaviorHarvestable __instance, Entity ___entity)
    {
        if (___entity.World.Side != EnumAppSide.Server || !___entity.WatchedAttributes.GetBool(Marker) ||
            ___entity.WatchedAttributes.GetBool(Stocked)) return;
        ___entity.WatchedAttributes.SetBool(Stocked, true);
        var world = ___entity.World;
        var inventory = __instance.Inventory;
        var slots = Enumerable.Range(0, inventory.Count).Select(index => inventory[index]).ToArray();
        var fat = world.GetItem(new AssetLocation("game:fat"))
            ?? throw new InvalidOperationException("Missing Arctic King fat drop.");
        var head = world.GetBlock(new AssetLocation("retrotale:arctickinghead-north"))
            ?? throw new InvalidOperationException("Missing Arctic King trophy drop.");
        var fatSlot = slots.FirstOrDefault(slot => slot.Itemstack?.Collectible.Code == fat.Code);
        if (fatSlot != null) fatSlot.Itemstack = null;
        var available = slots.Where(slot => slot.Empty).ToList();
        int fatLeft = 75;
        foreach (var slot in available.Take(Math.Max(0, available.Count - 1)))
        {
            int count = Math.Min(fatLeft, fat.MaxStackSize);
            slot.Itemstack = new ItemStack(fat, count);
            slot.MarkDirty();
            fatLeft -= count;
            if (fatLeft == 0) break;
        }
        if (available.LastOrDefault() is { } trophy)
        {
            trophy.Itemstack = new ItemStack(head);
            trophy.MarkDirty();
        }
        // The vanilla inventory has four slots. Drop any excess beside the carcass on harvest.
        while (fatLeft > 0)
        {
            int count = Math.Min(fatLeft, fat.MaxStackSize);
            world.SpawnItemEntity(new ItemStack(fat, count), ___entity.Pos.XYZ);
            fatLeft -= count;
        }
    }

    public void Dispose() => patch.UnpatchAll(patch.Id);
}

