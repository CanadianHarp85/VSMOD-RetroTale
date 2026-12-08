using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;

namespace RetroTale;

internal sealed class TownshipDeath : IDisposable
{
    private readonly Harmony patch = new("retrotale.township-death");

    public TownshipDeath(System.Func<int, DamageSource?, bool> retainInventory)
    {
        var method = AccessTools.DeclaredMethod(typeof(EntityBehaviorPlayerInventory),
            nameof(EntityBehaviorPlayerInventory.OnEntityDeath), [typeof(DamageSource)]);
        patch.Patch(method, prefix: new HarmonyMethod(
            typeof(TownshipDeath), nameof(BeforeInventoryDeath)));
        retain = retainInventory;
    }

    private static System.Func<int, DamageSource?, bool>? retain;

    // Vintage Story 1.22.7: this behavior only queues the inventory/armor drop.
    // Its keepContents property is shared by player entities, not a scoped hook.
    private static bool BeforeInventoryDeath(Entity ___entity, DamageSource? __0) =>
        ___entity.World.Side != EnumAppSide.Server || retain?.Invoke(___entity.Pos.Dimension, __0) != true;

    public void Dispose()
    {
        retain = null;
        patch.UnpatchAll(patch.Id);
    }
}
