using HarmonyLib;
using RetroTale.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace RetroTale;

internal sealed class VoidRifts(ICoreServerAPI api, System.Func<int, DestinationDefinition?> destinationFor)
{
    private static readonly AssetLocation DrifterCode = new("game:drifter-normal");
    private ModSystemRifts? engine;
    private System.Func<int>? nextRiftId;
    private Action? publish;
    private TagSetFast rustTag;

    internal void Start()
    {
        rustTag = api.EntityTagRegistry.CreateTagSet((IEnumerable<string>)["rust-creature"]);
        engine = api.ModLoader.GetModSystem<ModSystemRifts>();
        if (engine != null)
        {
            nextRiftId = AccessTools.PropertyGetter(typeof(ModSystemRifts), "NextRiftId")
                .CreateDelegate<System.Func<int>>(engine);
            publish = AccessTools.DeclaredMethod(typeof(ModSystemRifts), "UpdateServerRiftList")
                .CreateDelegate<Action>(engine);
            engine.OnTrySpawnRift += FilterRift;
        }
        api.Event.OnTrySpawnEntity += FilterCreature;
    }

    private void FilterRift(BlockPos pos, ref EnumHandling handling)
    {
        if (destinationFor(pos.dimension) is { Kind: "void", Id: not "voidspires" } or { Kind: "resolute" })
            handling = EnumHandling.PreventSubsequent;
    }

    private bool FilterCreature(IBlockAccessor accessor, ref EntityProperties properties, Vec3d position, long herd)
    {
        int dimension = new BlockPos(0).SetAndCorrectDimension(position).dimension;
        var definition = destinationFor(dimension);
        if (!IsRust(properties.Code) && !properties.Tags.Overlaps(rustTag)) return true;
        if (definition?.Kind is "rustworld" or "resolute") return false;
        if (definition?.Kind != "void") return true;
        return definition.Id == "voidspires" && ActiveRifts(dimension).Any(rift =>
            rift.Position.SquareDistanceTo(position) <= 100);
    }

    internal void Tick(EntityPos anchor, bool unevenTerrain = false)
    {
        if (engine == null || nextRiftId == null || publish == null ||
            api.World.Config.GetString("temporalRifts", "visible") == "off") return;
        var world = api.World;
        var active = ActiveRifts(anchor.Dimension).ToArray();
        if (active.Length == 0)
        {
            if (world.Rand.Next(18) != 0) return;
            var pos = Site(anchor, 12, 22);
            if (unevenTerrain)
            {
                var surface = Enumerable.Range(-10, 20).Reverse()
                    .Select(offset => pos.AddCopy(0, offset, 0)).FirstOrDefault(Safe);
                if (surface == null) return;
                pos = surface;
            }
            if (!Safe(pos) || PlayerRegionRifts.IsBlocked(api, pos)) return;
            double now = world.Calendar.TotalHours;
            var rift = new Rift
            {
                RiftId = nextRiftId(),
                Position = new Vec3d(pos.X + .5, pos.InternalY + .1, pos.Z + .5),
                Size = 2.3f,
                Visible = true,
                SpawnedTotalHours = now,
                DieAtTotalHours = now + 4
            };
            engine.riftsById[rift.RiftId] = rift;
            publish();
            return;
        }

        if (world.Rand.Next(3) != 0 || world.LoadedEntities.Values.Count(e =>
            e.Alive && e.Pos.Dimension == anchor.Dimension && IsRust(e.Code)) >= 4) return;
        var nearby = active.FirstOrDefault(rift =>
            rift.Position.SquareDistanceTo(anchor.XYZ) <= 32 * 32);
        if (nearby == null) return;
        var posNearRift = new BlockPos(0).SetAndCorrectDimension(nearby.Position)
            .AddCopy(world.Rand.Next(-4, 5), 0, world.Rand.Next(-4, 5));
        if (!Safe(posNearRift) || world.GetEntityType(DrifterCode) is not { } entityType) return;
        var drifter = world.ClassRegistry.CreateEntity(entityType);
        drifter.Pos.SetPos(posNearRift.X + .5, posNearRift.Y + .02, posNearRift.Z + .5);
        drifter.Pos.Dimension = posNearRift.dimension;
        world.SpawnEntity(drifter);
    }

    internal void Clear(int dimension)
    {
        if (engine == null) return;
        var toRemove = engine.riftsById.Values.Where(rift =>
            new BlockPos(0).SetAndCorrectDimension(rift.Position).dimension == dimension).ToArray();
        foreach (var rift in toRemove) engine.riftsById.Remove(rift.RiftId);
        if (toRemove.Length != 0) publish?.Invoke();
    }

    private IEnumerable<Rift> ActiveRifts(int dimension) => engine?.ServerRifts?.Where(rift =>
        rift.DieAtTotalHours > api.World.Calendar.TotalHours &&
        new BlockPos(0).SetAndCorrectDimension(rift.Position).dimension == dimension) ?? [];

    private BlockPos Site(EntityPos center, int minimum, int maximum)
    {
        double angle = api.World.Rand.NextDouble() * Math.Tau;
        int distance = api.World.Rand.Next(minimum, maximum);
        return new BlockPos((int)Math.Floor(center.X + Math.Cos(angle) * distance), Township.Floor + 1,
            (int)Math.Floor(center.Z + Math.Sin(angle) * distance), center.Dimension);
    }

    private bool Safe(BlockPos pos)
    {
        var acc = api.World.BlockAccessor;
        return acc.GetChunkAtBlockPos(pos) != null &&
            Math.Max(Math.Abs(pos.X - Township.X), Math.Abs(pos.Z - Township.Z)) > 4 &&
            acc.GetBlock(pos.DownCopy()).SideSolid[BlockFacing.UP.Index] &&
            acc.GetBlock(pos).Id == 0 && acc.GetBlock(pos.UpCopy()).Id == 0;
    }

    internal static bool IsRust(AssetLocation code) => code.Domain == "retrotale" && code.Path == "bulk" ||
        code.Domain == "game" && code.Path.Split('-')[0] is "drifter" or "shiver" or "bowtorn" or "locust" or "bell" or "eidolon" or "erel";

    internal void Dispose()
    {
        if (engine != null) engine.OnTrySpawnRift -= FilterRift;
        api.Event.OnTrySpawnEntity -= FilterCreature;
    }
}
