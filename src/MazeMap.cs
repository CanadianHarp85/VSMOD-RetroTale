using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace RetroTale;

/// <summary>
/// Keeps the Chart mod from drawing a dungeon before the player has walked it. Chart is found by name, so it stays optional.
/// What has been explored is remembered on the client, one small file per dungeon.
/// </summary>
internal sealed class MazeMap : IDisposable
{
    /// <summary>How many steps ahead of the player the map fills in. Steps go around walls, never through them.</summary>
    internal const int Sight = 9;
    private static MazeMap? active;
    private readonly Harmony patch = new("retrotale.maze-map");
    private readonly ICoreClientAPI api;
    private readonly DestinationCatalog destinations;
    private readonly long ticker;
    private readonly HashSet<(int X, int Z)> seen = [];
    private System.Reflection.MethodInfo? enqueue;
    private object? layer;
    private string? maze;
    private int dimension = int.MinValue;
    private BlockPos? last;
    private bool unsaved;
    private int beat;

    internal MazeMap(ICoreClientAPI api, DestinationCatalog destinations)
    {
        this.api = api;
        this.destinations = destinations;
        var type = AccessTools.TypeByName("Chart.Internal.DimensionAwareChunkMapLayer");
        if (type == null) return;
        var sample = AccessTools.DeclaredMethod(type, "TrySamplePixel");
        enqueue = AccessTools.DeclaredMethod(type, "EnqueueDirty", [typeof(int), typeof(int)]);
        if (sample == null || enqueue == null || sample.GetParameters().Length != 12)
        {
            api.Logger.Warning("[retrotale] This version of Chart draws maps differently, so dungeon maps show the whole maze.");
            enqueue = null;
            return;
        }
        patch.Patch(sample, prefix: new HarmonyMethod(typeof(MazeMap), nameof(BeforeSample)));
        active = this;
        ticker = api.Event.RegisterGameTickListener(_ => Tick(), 200);
        api.Event.LeaveWorld += Save;
    }

    /// <summary>Unexplored ground stays blank.</summary>
    internal static bool BeforeSample(int __4, int __5, int __6, int __7, int __8, ref bool __result)
    {
        if (active is not { } map || !map.Hides(__5 * __4 + __7, __6 * __4 + __8)) return true;
        __result = false;
        return false;
    }

    private bool Hides(int x, int z)
    {
        // The player can change dimension between two ticks, and Chart may draw first.
        if (api.World.Player?.Entity is { } me && me.Pos.Dimension != dimension) Enter(me.Pos.Dimension);
        return maze != null && !seen.Contains((x, z));
    }

    private void Tick()
    {
        if (api.World.Player?.Entity is not { } me) return;
        if (me.Pos.Dimension != dimension) Enter(me.Pos.Dimension);
        if (maze == null) return;
        if (++beat % 150 == 0) Save();
        var at = me.Pos.AsBlockPos;
        if (at.Equals(last)) return;
        last = at;
        var fresh = new HashSet<(int, int)>();
        foreach (var cell in Reach(api.World.BlockAccessor, at, Sight))
            if (seen.Add(cell)) fresh.Add((cell.X >> 5, cell.Z >> 5));
        if (fresh.Count == 0) return;
        unsaved = true;
        layer ??= api.ModLoader.GetModSystem<WorldMapManager>()?.MapLayers.FirstOrDefault(item => item.GetType().FullName == "Chart.Internal.DimensionAwareChunkMapLayer");
        if (layer != null)
            foreach (var (x, z) in fresh) enqueue!.Invoke(layer, [x, z]);
    }

    /// <summary>Every column within so many steps of a position, walking through open space only.</summary>
    internal static IEnumerable<(int X, int Z)> Reach(IBlockAccessor blocks, BlockPos from, int steps)
    {
        var found = new Dictionary<(int X, int Z), int> { [(from.X, from.Z)] = 0 };
        var queue = new Queue<(int X, int Z)>(found.Keys);
        var pos = from.Copy();
        while (queue.TryDequeue(out var cell))
        {
            int next = found[cell] + 1;
            if (next > steps) continue;
            foreach (var side in BlockFacing.HORIZONTALS)
            {
                var beside = (X: cell.X + side.Normali.X, Z: cell.Z + side.Normali.Z);
                if (found.ContainsKey(beside)) continue;
                // A wall fills the space at eye height. Chests and rubble don't.
                pos.Set(beside.X, from.Y + 1, beside.Z);
                var block = blocks.GetBlock(pos);
                if (block.CollisionBoxes is { Length: > 0 } && block.SideSolid[side.Opposite.Index]) continue;
                found[beside] = next;
                queue.Enqueue(beside);
            }
        }
        return found.Keys;
    }

    private void Enter(int now)
    {
        Save();
        dimension = now;
        seen.Clear();
        last = null;
        maze = null;
        if (now == 0) return;
        var code = Manifold.Api.Helpers.ManifoldAccess.GetClient(api)?.Dimensions.FirstOrDefault(item => item.InternalId == now)?.Code;
        if (code?.Domain != "retrotale" || code.Path.Length < 34) return;
        // The code is the destination's name with underscores, then the link's id.
        if (destinations.Get(code.Path[..^33].Replace('_', '-'))?.Kind != "dungeon") return;
        maze = code.Path;
        try
        {
            if (!File.Exists(Store)) return;
            using var reader = new BinaryReader(File.OpenRead(Store));
            for (int left = reader.ReadInt32(); left > 0; left--) seen.Add((reader.ReadInt32(), reader.ReadInt32()));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            api.Logger.Warning("[retrotale] Could not read the explored map of {0}: {1}", maze, error.Message);
        }
    }

    private string Store => Path.Combine(api.GetOrCreateDataPath(Path.Combine("ModData", "RetroTale", "explored")), $"{api.World.SavegameIdentifier}_{maze}.bin");

    private void Save()
    {
        if (!unsaved || maze == null) return;
        unsaved = false;
        try
        {
            using var writer = new BinaryWriter(File.Create(Store));
            writer.Write(seen.Count);
            foreach (var (x, z) in seen) { writer.Write(x); writer.Write(z); }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            api.Logger.Warning("[retrotale] Could not save the explored map of {0}: {1}", maze, error.Message);
        }
    }

    public void Dispose()
    {
        Save();
        if (active == this) active = null;
        patch.UnpatchAll(patch.Id);
        api.Event.UnregisterGameTickListener(ticker);
        api.Event.LeaveWorld -= Save;
    }
}
