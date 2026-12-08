using System.Buffers.Binary;
using System.Security.Cryptography;
using Manifold.Api.Server;
using Manifold.Api.Transitions;
using RetroTale.Core;
using Vintagestory.API.Common;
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

internal sealed class DestinationInstances(ICoreServerAPI api, IManifoldServer manifold)
{
    private const string InstanceMarker = "retrotale-link";
    private readonly Dictionary<Guid, Township> strategies = new();
    internal void Register(DestinationInstance instance)
    {
        var link = instance.Link;
        var code = new AssetLocation(link.DimensionCode);
        var strategy = new Township(link.Seed);
        strategies[link.Id] = strategy;
        try
        {
            manifold.Registry.Define(code).Persistent()
                .WithMetadata(InstanceMarker, link.Id.ToString("N"))
                .WithWorldgen(strategy)
                .WithFixedSpawn(new BlockPos(Township.X, Township.Floor + 1, Township.Z, 0))
                .WithGenerationRadius(1).WithRespawnBehavior(RespawnBehavior.Overworld)
                .Create();
        }
        catch
        {
            strategies.Remove(link.Id);
            throw;
        }
    }

    internal Township? Strategy(Guid link) => strategies.GetValueOrDefault(link);

    internal BlockPos? Endpoint(DestinationInstance instance)
    {
        var dimension = manifold.Registry.Get(new AssetLocation(instance.Link.DimensionCode));
        return dimension == null ? null : new BlockPos(Township.X, Township.Floor + 1, Township.Z, dimension.InternalId);
    }

    internal void Prepare(DestinationInstance instance)
    {
        var endpoint = Endpoint(instance) ?? throw new InvalidOperationException("Destination endpoint is unavailable.");
        manifold.GenerateRegion(new AssetLocation(instance.Link.DimensionCode), endpoint);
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
        api.ChatCommands.ExecuteUnparsed($"/manifold purge {code}", new TextCommandCallingArgs { Caller = caller });
        return manifold.Registry.Get(code) == null;
    }
}
