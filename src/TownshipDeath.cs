using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;

namespace RetroTale;

internal sealed class TownshipDeath : IDisposable
{
    private readonly Harmony patch = new("retrotale.township-death");

    public TownshipDeath(int dimension)
    {
        var method = AccessTools.DeclaredMethod(typeof(EntityBehaviorPlayerInventory),
            nameof(EntityBehaviorPlayerInventory.OnEntityDeath), [typeof(DamageSource)]);
        patch.Patch(method, prefix: new HarmonyMethod(
            typeof(TownshipDeath), nameof(BeforeInventoryDeath)));
        township = dimension;
    }

    private static int township = -1;

    // Vintage Story 1.22.7: this behavior only queues the inventory/armor drop.
    // Its keepContents property is shared by player entities, not a scoped hook.
    private static bool BeforeInventoryDeath(Entity ___entity, DamageSource? __0) =>
        ___entity.World.Side != EnumAppSide.Server || ___entity.Pos.Dimension != township ||
        __0?.Source == EnumDamageSource.Void;

    public void Dispose()
    {
        township = -1;
        patch.UnpatchAll(patch.Id);
    }
}
