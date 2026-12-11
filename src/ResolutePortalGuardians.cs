using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace RetroTale;

public sealed class ResolutePortalGuardians : ModSystem
{
    private const string Rolled = "retrotale:stableBeaconArchRoll";
    private const int BeaconRange = 6;
    private static readonly AssetLocation GuardianCode = new("retrotale", "archvalkoyev");
    private long listener;
    private ICoreServerAPI? api;

    public override void StartServerSide(ICoreServerAPI server)
    {
        api = server;
        if (server.ModLoader.IsModEnabled("stabilityspikes"))
            listener = server.Event.RegisterGameTickListener(_ => CheckRifts(server), 2000);
    }

    private static void CheckRifts(ICoreServerAPI server)
    {
        var world = server.World;
        var type = world.GetEntityType(GuardianCode);
        if (type == null) return;
        foreach (var rift in world.LoadedEntities.Values.ToArray())
        {
            if (!rift.Alive || rift.Code is not { Domain: "standresolute", Path: "resoluterift" }
                || rift.WatchedAttributes.GetBool(Rolled))
                continue;
            var origin = rift.Pos.AsBlockPos;
            if (!HasBeacon(world.BlockAccessor, origin, "stablebeacon")) continue;

            rift.WatchedAttributes.SetBool(Rolled, true);
            if (world.Rand.Next(50) != 0) continue;

            var guardian = world.ClassRegistry.CreateEntity(type);
            guardian.Pos.SetPos(rift.Pos.X, rift.Pos.Y, rift.Pos.Z);
            guardian.Pos.Dimension = rift.Pos.Dimension;
            world.SpawnEntity(guardian);
        }
    }

    internal static bool HasBeacon(IBlockAccessor blocks, BlockPos origin, string beacon)
    {
        var pos = origin.Copy();
        for (int dx = -BeaconRange; dx <= BeaconRange; dx++)
        for (int dy = -BeaconRange; dy <= BeaconRange; dy++)
        for (int dz = -BeaconRange; dz <= BeaconRange; dz++)
        {
            if (dx * dx + dy * dy + dz * dz > BeaconRange * BeaconRange) continue;
            pos.Set(origin.X + dx, origin.Y + dy, origin.Z + dz);
            if (blocks.GetBlock(pos).Code is { Domain: "stabilityspikes" } code &&
                (code.Path == beacon || code.Path.StartsWith(beacon + "-mounted-", StringComparison.Ordinal)))
                return true;
        }
        return false;
    }

    public override void Dispose()
    {
        if (listener != 0) api?.Event.UnregisterGameTickListener(listener);
    }
}
