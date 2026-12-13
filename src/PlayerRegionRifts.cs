using System.Runtime.CompilerServices;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace RetroTale;

internal static class PlayerRegionRifts
{
    private sealed record Guard(System.Func<BlockPos, bool>? Blocks);
    private static readonly ConditionalWeakTable<ICoreAPI, Guard> Guards = new();

    internal static bool IsBlocked(ICoreAPI api, BlockPos site) => Guards.GetValue(api, Find).Blocks?.Invoke(site) == true;

    private static Guard Find(ICoreAPI api)
    {
        var regions = api.ModLoader.GetModSystem("RustRemover.PlayerRegions");
        return new Guard(regions?.GetType().GetMethod("BlocksNaturalRift", [typeof(BlockPos)])
            ?.CreateDelegate<System.Func<BlockPos, bool>>(regions));
    }
}
