using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace RetroTale;

/// <summary>
/// Since 1.23 the game takes a teleport's dimension from its height, 32768 blocks per dimension. Manifold 0.6.1 was made
/// for 1.22: it moves the player to the dimension and then teleports to the plain height, which now puts them back in the
/// overworld. This adds the dimension to that height. A Manifold that already does so is left alone.
/// </summary>
public sealed class DiscTravel : ModSystem
{
    private static readonly Harmony harmony = new("retrotale.disc-travel");
    private static readonly Dictionary<string, int> heading = [];
    private static int? dimension;

    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Server;

    public override void StartServerSide(ICoreServerAPI api)
    {
        var teleporter = AccessTools.TypeByName("Manifold.Internal.PlayerTeleporter");
        var exact = teleporter == null ? null : AccessTools.DeclaredMethod(teleporter, "TeleportExact");
        var issue = teleporter == null ? null : AccessTools.DeclaredMethod(teleporter, "Issue");
        var teleport = AccessTools.DeclaredMethod(typeof(EntityPlayer), nameof(EntityPlayer.TeleportToDouble));
        if (exact == null || issue == null || teleport == null)
        {
            Mod.Logger.Notification("Manifold's player teleport has changed, so it is used as it is.");
            return;
        }
        harmony.Patch(exact, prefix: new HarmonyMethod(typeof(DiscTravel), nameof(BeforeExact)));
        harmony.Patch(issue, prefix: new HarmonyMethod(typeof(DiscTravel), nameof(BeforeIssue)), finalizer: new HarmonyMethod(typeof(DiscTravel), nameof(AfterIssue)));
        harmony.Patch(teleport, prefix: new HarmonyMethod(typeof(DiscTravel), nameof(BeforeTeleport)));
    }

    public override void Dispose()
    {
        harmony.UnpatchAll(harmony.Id);
        heading.Clear();
        dimension = null;
    }

    private static void BeforeExact(IServerPlayer __0, int __1) => heading[__0.PlayerUID] = __1;

    // Manifold can send a player on once more after a first teleport was overtaken by a second one.
    private static void BeforeIssue(IServerPlayer __0) => dimension = heading.TryGetValue(__0.PlayerUID, out int to) ? to : __0.Entity.Pos.Dimension;

    private static void AfterIssue() => dimension = null;

    private static void BeforeTeleport(ref double __1)
    {
        if (dimension is { } to && __1 is >= 0 and < BlockPos.DimensionBoundary) __1 += (double)to * BlockPos.DimensionBoundary;
    }
}
