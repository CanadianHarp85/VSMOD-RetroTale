using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace RetroTale;

/// <summary>
/// Lets creatures notice each other and the player inside other dimensions. The game limits its entity search to the
/// height of the normal world, but entities in another dimension are filed 32768 blocks higher per dimension. Without
/// this, chasing, fleeing, throwing and watching never find a target in any disc.
/// </summary>
public sealed class DiscSenses : ModSystem
{
    private const int ChunkSize = 32, CellSize = 8, CellsPerChunk = ChunkSize / CellSize;
    private static readonly Harmony harmony = new("retrotale.disc-senses");
    private static readonly object gate = new();
    // Client and server share the patch in single player.
    private static int users;

    public override void Start(ICoreAPI api)
    {
        lock (gate)
        {
            if (users++ > 0) return;
            var walk = AccessTools.Method(typeof(EntityPartitioning), nameof(EntityPartitioning.WalkEntities),
                [typeof(double), typeof(double), typeof(double), typeof(double), typeof(ActionConsumable<Entity>), typeof(EntityPartitioning.RangeTestDelegate), typeof(EnumEntitySearchType)]);
            if (walk == null) Mod.Logger.Warning("Creatures in discs will not notice targets: the game's entity search has changed.");
            else harmony.Patch(walk, prefix: new HarmonyMethod(typeof(DiscSenses), nameof(BeforeWalk)));
        }
    }

    public override void Dispose()
    {
        lock (gate) if (--users == 0) harmony.UnpatchAll(harmony.Id);
    }

    private static bool BeforeWalk(EntityPartitioning __instance, ICoreAPI ___api, double centerPosX, double centerPosY, double centerPosZ, double radius,
        ActionConsumable<Entity> callback, EntityPartitioning.RangeTestDelegate? onRangeTest, EnumEntitySearchType searchType)
    {
        if (centerPosY < BlockPos.DimensionBoundary) return true;
        var blocks = ___api.World.BlockAccessor;
        int Cell(double at, int size) => (int)GameMath.Clamp(at / CellSize, 0, size / CellSize - 1);
        int minX = Cell(centerPosX - radius, blocks.MapSizeX), maxX = Cell(centerPosX + radius, blocks.MapSizeX);
        int minZ = Cell(centerPosZ - radius, blocks.MapSizeZ), maxZ = Cell(centerPosZ + radius, blocks.MapSizeZ);
        // Stay inside the searcher's own dimension.
        double floor = Math.Floor(centerPosY / BlockPos.DimensionBoundary) * BlockPos.DimensionBoundary;
        int minY = (int)(Math.Max(floor, centerPosY - radius) / ChunkSize), maxY = (int)(Math.Min(floor + BlockPos.DimensionBoundary - 1, centerPosY + radius) / ChunkSize);
        long sizeX = blocks.MapSizeX / ChunkSize, sizeZ = blocks.MapSizeZ / ChunkSize;
        double reach = radius * radius;

        for (int y = minY; y <= maxY; y++)
        for (int z = minZ; z <= maxZ; z++)
        for (int x = minX; x <= maxX; x++)
        {
            if (!__instance.Partitions.TryGetValue(MapUtil.Index3dL(x / CellsPerChunk, y, z / CellsPerChunk, sizeX, sizeZ), out var chunk)) continue;
            var cells = searchType == EnumEntitySearchType.Creatures ? chunk.Entities : chunk.InanimateEntities;
            if (cells?[z % CellsPerChunk * CellsPerChunk + x % CellsPerChunk] is not { } found) continue;
            foreach (var entity in found)
                if ((onRangeTest == null || onRangeTest(entity, centerPosX, centerPosY, centerPosZ, reach)) && !callback(entity)) return false;
        }
        return false;
    }
}
