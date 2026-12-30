using System.Text.Json;
using RetroTale.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace RetroTale;

/// <summary>Keeps the discs listed in config/disc-spawns.json populated around their visitors.</summary>
internal sealed class DiscSpawns(ICoreServerAPI api, System.Func<int, DestinationDefinition?> destinationFor)
{
    private sealed record Species(string Code, int Weight, int Cap, int Min = 1, int Max = 1, bool Air = false);
    private Dictionary<string, Species[]> discs = [];

    internal void Start()
    {
        var asset = api.Assets.Get(new AssetLocation("retrotale:config/disc-spawns.json"));
        discs = JsonSerializer.Deserialize<Dictionary<string, Species[]>>(asset.ToText(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        foreach (var species in discs.Values.SelectMany(list => list))
            if (api.World.GetEntityType(new AssetLocation(species.Code)) == null || species.Weight < 1 || species.Cap < 1)
                throw new InvalidOperationException($"Invalid disc spawn {species.Code}.");
        api.Event.RegisterGameTickListener(_ => Tick(), 9000);
    }

    private void Tick()
    {
        foreach (var party in api.World.AllOnlinePlayers.Where(player => player.Entity is { Alive: true } &&
            player.WorldData.CurrentGameMode != EnumGameMode.Spectator).GroupBy(player => player.Entity.Pos.Dimension))
        {
            if (destinationFor(party.Key) is not { } home || !discs.ContainsKey(home.Id)) continue;
            var visitors = party.Select(player => player.Entity).ToArray();
            for (int i = 0; i < 2; i++)
                Populate(home.Id, party.Key, visitors[api.World.Rand.Next(visitors.Length)].Pos.AsBlockPos, visitors);
        }
    }

    /// <summary>Tries to add one group near a position. Returns how many creatures appeared.</summary>
    internal int Populate(string disc, int dimension, BlockPos anchor, IReadOnlyList<Entity> visitors)
    {
        var world = api.World;
        if (!discs.TryGetValue(disc, out var all)) return 0;
        var alive = world.LoadedEntities.Values.Where(entity => entity.Alive && entity.Pos.Dimension == dimension)
            .GroupBy(entity => entity.Code.ToString()).ToDictionary(group => group.Key, group => group.Count());
        var open = all.Where(species => alive.GetValueOrDefault(species.Code) < species.Cap).ToArray();
        if (open.Length == 0) return 0;
        int roll = world.Rand.Next(open.Sum(species => species.Weight));
        var chosen = open.First(species => (roll -= species.Weight) < 0);
        var type = world.GetEntityType(new AssetLocation(chosen.Code))!;
        for (int attempt = 0; attempt < 24; attempt++)
        {
            double angle = world.Rand.NextDouble() * Math.Tau;
            int radius = world.Rand.Next(18, 42);
            var column = anchor.AddCopy((int)(Math.Cos(angle) * radius), 0, (int)(Math.Sin(angle) * radius));
            if (FindFloor(column, type, chosen.Air) is not { } site ||
                visitors.Any(visitor => visitor.Pos.SquareDistanceTo(site.ToVec3d()) < 15 * 15)) continue;
            int count = Math.Min(chosen.Cap - alive.GetValueOrDefault(chosen.Code), world.Rand.Next(chosen.Min, chosen.Max + 1));
            int spawned = 0;
            for (int i = 0; i < count; i++)
            {
                var spot = i == 0 ? site : FindFloor(site.AddCopy(world.Rand.Next(-3, 4), 0, world.Rand.Next(-3, 4)), type, chosen.Air);
                if (spot == null) continue;
                Spawn(world, type, spot);
                spawned++;
            }
            return spawned;
        }
        return 0;
    }

    internal static Entity Spawn(IWorldAccessor world, EntityProperties type, BlockPos site)
    {
        var entity = world.ClassRegistry.CreateEntity(type);
        entity.Pos.SetPos(site.X + .5, site.Y + .02, site.Z + .5);
        entity.Pos.Dimension = site.dimension;
        entity.Pos.Yaw = (float)(world.Rand.NextDouble() * Math.Tau);
        world.SpawnEntity(entity);
        return entity;
    }

    /// <summary>The nearest standing room above or below a position, searched outward from its height.</summary>
    internal BlockPos? FindFloor(BlockPos column, EntityProperties type, bool air = false)
    {
        var blocks = api.World.BlockAccessor;
        if (blocks.GetChunkAtBlockPos(column) == null) return null;
        for (int step = 0; step <= 36; step++)
        {
            var site = column.AddCopy(0, step % 2 == 0 ? step / 2 : -(step + 1) / 2, 0);
            if (site.Y < 2 || blocks.GetChunkAtBlockPos(site) == null || blocks.GetChunkAtBlockPos(site.DownCopy()) == null ||
                !blocks.GetBlock(site.DownCopy()).SideSolid[BlockFacing.UP.Index] ||
                blocks.GetBlock(site.DownCopy(), BlockLayersAccess.Fluid).Id != 0) continue;
            if (air) site.Y += 4;
            float half = type.CollisionBoxSize.X / 2;
            var box = new Cuboidf(-half, 0, -half, half, type.CollisionBoxSize.Y, half);
            if (blocks.GetBlock(site, BlockLayersAccess.Fluid).Id == 0 && !api.World.CollisionTester.IsColliding(blocks, box,
                new Vec3d(site.X + .5, site.InternalY + .04, site.Z + .5), false)) return site;
        }
        return null;
    }
}
