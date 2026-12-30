using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using Manifold.Api.Server;
using Manifold.Api.Transitions;
using Manifold.Api.Worldgen;
using RetroTale.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace RetroTale;

internal sealed record DestinationInstance(LinkState Link, int X, int Y, int Z, int OriginDimension)
{
    internal BlockPos Origin => new(X, Y, Z, OriginDimension);

    internal static DestinationInstance Create(DestinationDefinition home, BlockPos origin, long now)
    {
        var id = Guid.NewGuid();
        int seed = BinaryPrimitives.ReadInt32LittleEndian(SHA256.HashData(id.ToByteArray()));
        var code = $"retrotale:{home.Id.Replace('-', '_')}_{id:N}";
        long? deadline = home.VisitMinutes is int minutes ? now + minutes * 60_000L : null;
        return new DestinationInstance(new LinkState(id, home.Id, code, home.Color, now, deadline, seed),
            origin.X, origin.Y, origin.Z, origin.dimension);
    }
}

internal sealed class DestinationInstances(ICoreServerAPI api, IManifoldServer manifold, DestinationCatalog catalog,
    VoidEncounters voidEncounters)
{
    private const string InstanceMarker = "retrotale-link";
    private readonly Dictionary<Guid, IWorldgenStrategy> strategies = new();
    private readonly Dictionary<AssetLocation, BlockPos> pendingRelights = new();
    private bool loadingRelight;
    private const string PoolRepairKey = "retrotale-mycodom-pools-v1";
    private HashSet<Guid>? repairedPools;
    internal void Register(DestinationInstance instance)
    {
        var link = instance.Link;
        var code = new AssetLocation(link.DimensionCode);
        var definition = catalog.Get(link.DestinationId) ??
            throw new InvalidOperationException($"Unknown RetroTale destination {link.DestinationId}.");
        IWorldgenStrategy strategy = definition.Kind switch
        {
            _ when definition.Id == "deserted-valley" => new DesertedValley(link.Seed),
            _ when definition.Id == "skytedel" => new Skytedel(link.Seed),
            _ when definition.Id == "nihlium" => new Nihlium(link.Seed),
            "losting" => new Losting(link.Seed),
            "geode" => new Rikstenyta(link.Seed),
            "lava" => new Canaglia(link.Seed),
            "gravel" => new Shifted(link.Seed),
            "flowers" => new Flos(link.Seed),
            "clayverns" => new Terra(link.Seed),
            _ when OverworldPocket.Supports(definition.Id) => new OverworldPocket(link.Seed, definition.Id),
            "fungal" => new Mycodom(link.Seed, definition),
            "void" => new VoidPocket(link.Seed, definition),
            "dungeon" => new DungeonPocket(link.Seed, definition),
            "rustworld" => new RustPocket(link.Seed, definition),
            "haunted" => new HauntedDisc(link.Seed),
            "resolute" => new ResolutePocket(link.Seed, definition),
            _ when definition.Id == Directive.TownshipId => new Township(link.Seed),
            _ => throw new InvalidOperationException($"No generator for {definition.Id}.")
        };
        strategies[link.Id] = strategy;
        try
        {
            var builder = manifold.Registry.Define(code).Persistent()
                .WithMetadata(InstanceMarker, link.Id.ToString("N"))
                .WithWorldgen(strategy)
                .WithFixedSpawn(new BlockPos(Township.X, Township.Floor + 1, Township.Z, 0))
                .WithGenerationRadius(definition.Id switch { "discus" or "haunted-disc" => 4,
                    "nihlium" => 3,
                    "skytedel" or "evergrowth" or "cathedral-of-eternity" => 2, _ => 1 })
                .WithRespawnBehavior(RespawnBehavior.Overworld);
            if (definition.Kind is "void" or "haunted" or "losting") builder.WithDarkSky(104);
            if (MapTop(definition) is int top) builder.WithMetadata("chart:scanTopY", top);
            builder.Create();
        }
        catch
        {
            strategies.Remove(link.Id);
            throw;
        }
    }

    /// <summary>
    /// Where the Chart mod starts looking for ground when it draws the map. Roofed discs need this, or their map is only the roof.
    /// Open discs return null.
    /// </summary>
    internal static int? MapTop(DestinationDefinition definition) => definition switch
    {
        { Id: "void-monarchium" } => Township.Floor + 8,
        { Id: "hollow-of-rust" } => Township.Floor + 7,
        { Kind: "dungeon" } => Township.Floor + 6,
        { Kind: "fungal" } => Township.Floor + 20,
        { Kind: "lava" } => Township.Floor + 7,
        // One below the dark sky.
        { Kind: "void" or "haunted" or "losting" } => 103,
        _ => null
    };

    /// <summary>Corrects each existing Mycodom's pools once, the first time its cavern is loaded.</summary>
    internal void RepairMycodomPools()
    {
        var repaired = RepairedPools();
        foreach (var (id, strategy) in strategies)
        {
            if (strategy is not Mycodom cavern || repaired.Contains(id)) continue;
            var dimension = manifold.Registry.All.FirstOrDefault(candidate =>
                candidate.Metadata.TryGetValue(InstanceMarker, out var marker) && Equals(marker, id.ToString("N")));
            if (dimension == null) continue;
            // Lighting is left alone: these caverns use their own stored block light.
            var accessor = api.World.GetBlockAccessor(true, false, false);
            if (cavern.RepairPools(api.World, accessor, dimension.InternalId) is not int changed) continue;
            MarkPoolsRepaired(id);
            if (changed > 0) api.Logger.Notification("[retrotale] Filled in {0} pool blocks in {1}.", changed, dimension.Code);
        }
    }

    private HashSet<Guid> RepairedPools()
    {
        if (repairedPools != null) return repairedPools;
        var data = api.WorldManager.SaveGame.GetData(PoolRepairKey);
        return repairedPools = data == null ? [] : JsonSerializer.Deserialize<HashSet<Guid>>(data) ?? [];
    }

    private void MarkPoolsRepaired(Guid id)
    {
        RepairedPools().Add(id);
        api.WorldManager.SaveGame.StoreData(PoolRepairKey, JsonSerializer.SerializeToUtf8Bytes(repairedPools));
    }

    internal IWorldgenStrategy? Strategy(Guid link) => strategies.GetValueOrDefault(link);

    internal BlockPos? Endpoint(DestinationInstance instance)
    {
        var dimension = manifold.Registry.Get(new AssetLocation(instance.Link.DimensionCode));
        return dimension == null ? null : new BlockPos(Township.X, Township.Floor + 1, Township.Z, dimension.InternalId);
    }

    internal void Prepare(DestinationInstance instance)
    {
        var endpoint = Endpoint(instance) ?? throw new InvalidOperationException("Destination endpoint is unavailable.");
        manifold.GenerateRegion(new AssetLocation(instance.Link.DimensionCode), endpoint);
        if (Strategy(instance.Link.Id) is OverworldPocket pocket)
            pocket.SpawnEncounters(endpoint.dimension);
        if (Strategy(instance.Link.Id) is VoidPocket voidPocket)
            voidEncounters.StockHovels(voidPocket, endpoint.dimension);
        if (Strategy(instance.Link.Id) is DungeonPocket dungeon)
            dungeon.SpawnEncounters(endpoint.dimension);
        if (Strategy(instance.Link.Id) is RustPocket rust)
            rust.SpawnEncounters(endpoint.dimension);
        if (Strategy(instance.Link.Id) is Skytedel city)
            city.SpawnEncounters(endpoint.dimension);
        if (Strategy(instance.Link.Id) is Nihlium impactField)
            impactField.SpawnEncounters(endpoint.dimension);
        if (Strategy(instance.Link.Id) is Losting forest)
            forest.SpawnEncounters(endpoint.dimension);
        if (Strategy(instance.Link.Id) is DiscTerrain terrain)
            terrain.SpawnEncounters(endpoint.dimension);
        if (Strategy(instance.Link.Id) is ResolutePocket resolute)
            resolute.SpawnEncounters(endpoint.dimension, api.ModLoader.GetModSystem<ResoluteGuardians>());
        if (Strategy(instance.Link.Id) is Mycodom cavern)
        {
            MarkPoolsRepaired(instance.Link.Id);
            cavern.TrackGeneratedLights(api.World.BlockAccessor);
            if (cavern.EmitsLight) RelightCavern(instance, endpoint);
            if (cavern.HasDimLighting)
                api.Event.RegisterCallback(_ =>
                {
                    if (Strategy(instance.Link.Id) != cavern) return;
                    var columns = cavern.InitializeDimLight(api.World.BlockAccessor);
                    foreach (var player in manifold.GetPlayersIn(new AssetLocation(instance.Link.DimensionCode)))
                    foreach (var (x, z) in columns)
                        api.WorldManager.ForceSendChunkColumn(player, x, z, endpoint.dimension);
                }, 12000);
        }
    }

    private void RelightCavern(DestinationInstance instance, BlockPos endpoint)
    {
        pendingRelights[new AssetLocation(instance.Link.DimensionCode)] = endpoint;
        if (!loadingRelight) ProcessRelights();
    }

    private void ProcessRelights()
    {
        loadingRelight = pendingRelights.Count != 0;
        if (!loadingRelight) return;
        var (destination, arrival) = pendingRelights.First();
        pendingRelights.Remove(destination);
        int chunkX = arrival.X >> 5, chunkZ = arrival.Z >> 5;
        void Relight()
        {
            if (manifold.Registry.Get(destination)?.InternalId == arrival.dimension)
                manifold.RelightRegion(destination, arrival.AddCopy(-47, -10, -47), arrival.AddCopy(47, 31, 47));
            api.Event.RegisterCallback(_ => ProcessRelights(), 1500);
        }
        // Both caverns use the same base map columns. Queue one lighting pass at a time.
        bool baseLoaded = Enumerable.Range(chunkX - 1, 3).All(x =>
            Enumerable.Range(chunkZ - 1, 3).All(z => api.WorldManager.GetMapChunk(x, z) != null));
        if (baseLoaded) { Relight(); return; }
        api.WorldManager.LoadChunkColumnPriority(chunkX - 1, chunkZ - 1, chunkX + 1, chunkZ + 1,
            new ChunkLoadOptions
            {
                OnLoaded = () => api.Event.EnqueueMainThreadTask(Relight, "retrotale-mycodom-light")
            });
    }

    internal bool TryPurge(DestinationInstance instance)
    {
        var link = instance.Link;
        var code = new AssetLocation(link.DimensionCode);
        if (!TryPurge(code, link.Id)) return false;
        strategies.Remove(link.Id);
        return true;
    }

    internal IEnumerable<(AssetLocation Code, Guid Id)> OwnedDimensions()
    {
        foreach (var dimension in manifold.Registry.All)
        {
            if (dimension.Code.Domain == "retrotale" &&
                dimension.Metadata.TryGetValue(InstanceMarker, out var marker) &&
                marker is string encoded && Guid.TryParseExact(encoded, "N", out var id))
                yield return (dimension.Code, id);
        }
    }

    internal bool TryPurge(AssetLocation code, Guid id)
    {
        var dimension = manifold.Registry.Get(code);
        if (dimension == null) return true;
        if (code.Domain != "retrotale" ||
            !dimension.Metadata.TryGetValue(InstanceMarker, out var marker) ||
            !Equals(marker, id.ToString("N")) ||
            !code.Path.EndsWith($"_{id:N}", StringComparison.Ordinal) ||
            manifold.GetPlayersIn(code).Count > 0)
            return false;

        var caller = new Caller { Type = EnumCallerType.Console, CallerPrivileges = [Privilege.controlserver] };
        var inhabitants = api.World.LoadedEntities.Values
            .Where(entity => entity is not EntityPlayer && entity.Pos.Dimension == dimension.InternalId)
            .ToArray();
        api.ChatCommands.ExecuteUnparsed($"/manifold purge {code}", new TextCommandCallingArgs { Caller = caller });
        if (manifold.Registry.Get(code) != null) return false;
        voidEncounters.ClearRifts(dimension.InternalId);
        api.ModLoader.GetModSystem<ResoluteGuardians>()?.Clear(dimension.InternalId);
        // Manifold may immediately recycle the dimension number. Clear any live entities
        // it left behind before another link can claim that number.
        foreach (var entity in inhabitants)
            if (api.World.LoadedEntities.ContainsKey(entity.EntityId))
                api.World.DespawnEntity(entity, new EntityDespawnData { Reason = EnumDespawnReason.Removed });
        return true;
    }
}
