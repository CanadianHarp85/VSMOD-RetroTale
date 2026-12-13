using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace RetroTale;

internal sealed class SanzuRifts(ICoreServerAPI api, RetroSystem retro)
{
    private const string ExpiryKey = "retrotale-sanzu-expiry";
    private static readonly AssetLocation RiftCode = new("standresolute:sanzurift");
    private static readonly AssetLocation Thunder = new("game:sounds/weather/lightning-near");
    private readonly CollisionTester collision = new();
    private readonly Dictionary<int, long> nextRoll = [];
    private int[]? soil;

    internal void OnSpikePlacement(IServerPlayer player, int oldBlockId, BlockSelection selection, ItemStack stack)
    {
        if (stack?.Collectible.Code is not { Domain: "stabilityspikes" } code ||
            selection?.Position is not { } pos || player.Entity.Pos.Dimension != pos.dimension) return;
        var blocks = api.World.BlockAccessor;
        var placed = blocks.GetBlock(pos, BlockLayersAccess.Solid);
        if (DevicePath(placed) != code.Path) return;

        bool unstableSpike = code.Path is "instabilityspike-basic" or "instabilityspike-empowered";
        if (unstableSpike)
        {
            var origin = pos.Copy();
            int radius = code.Path == "instabilityspike-empowered" ? 6 : 4;
            api.Event.RegisterCallback(_ =>
            {
                if (blocks.GetChunkAtBlockPos(origin) != null &&
                    blocks.GetBlock(origin, BlockLayersAccess.Solid).Id == placed.Id)
                    DamageSoil(player, origin, radius);
            }, 30_000);
        }
        if (unstableSpike || code.Path is "stabilityspike-basic" or "stabilityspike-empowered"
            or "stablebeacon" or "unstablebeacon" or "stabilitylantern" or "instabilitylantern")
        {
            if (api.World.Rand.Next(20) == 0 &&
                !Rifts().Any(rift => rift.Pos.Dimension == pos.dimension &&
                    rift.Pos.XYZ.SquareDistanceTo(new Vec3d(pos.X + .5, pos.InternalY, pos.Z + .5)) < 144))
                TryOpen(pos, 3, 6, temporary: false);
        }
    }

    private static string? DevicePath(Block block) => block.Code?.Domain == "stabilityspikes"
        ? block.Attributes?["uprightCode"].AsString(block.Code.Path) ?? block.Code.Path
        : null;

    internal void Tick()
    {
        long now = RetroSystem.Now;
        var rifts = Rifts().ToArray();
        foreach (var rift in rifts)
        {
            long expires = rift.WatchedAttributes.GetLong(ExpiryKey);
            if (expires > 0 && now >= expires) rift.Die(EnumDespawnReason.Expire);
        }

        var parties = api.World.AllOnlinePlayers.OfType<IServerPlayer>()
            .Where(player => player.ConnectionState == EnumClientState.Playing &&
                player.Entity is { Alive: true, Teleporting: false } entity &&
                retro.RestrictsTemporalGears(entity.Pos.Dimension))
            .ToLookup(player => player.Entity.Pos.Dimension);
        foreach (int dimension in nextRoll.Keys.Where(dimension => !parties.Contains(dimension)).ToArray())
            nextRoll.Remove(dimension);
        foreach (var party in parties)
        {
            var active = rifts.Where(rift => rift.Alive && rift.Pos.Dimension == party.Key).ToArray();
            if (active.Length == 0)
            {
                if (!nextRoll.TryGetValue(party.Key, out long due)) nextRoll[party.Key] = now + 60_000;
                else if (now >= due)
                {
                    nextRoll[party.Key] = now + 60_000;
                    if (api.World.Rand.Next(12) == 0) TryOpen(party.First().Entity.Pos.AsBlockPos, 10, 22, temporary: true);
                }
                continue;
            }
            nextRoll.Remove(party.Key);
            foreach (var player in party)
            {
                var pos = player.Entity.Pos;
                if (active.Any(rift => Math.Abs(rift.Pos.InternalY - pos.InternalY) < 1.6 &&
                        rift.Pos.XYZ.SquareDistanceTo(pos.XYZ) < 1.7))
                    retro.TryReturnThroughSanzu(player);
            }
        }
    }

    private IEnumerable<Entity> Rifts() => api.World.LoadedEntities.Values.Where(rift => rift.Alive && rift.Code == RiftCode);

    private void DamageSoil(IServerPlayer player, BlockPos origin, int radius)
    {
        var blocks = api.World.BlockAccessor;
        for (int x = -radius; x <= radius; x++)
        for (int z = -radius; z <= radius; z++)
        {
            if (x * x + z * z > radius * radius) continue;
            for (int y = 1; y >= -3; y--)
            {
                var pos = origin.AddCopy(x, y, z);
                if (pos.Y < 0 || pos.Y >= blocks.MapSizeY - 1 ||
                    !blocks.IsValidPos(pos) || blocks.GetChunkAtBlockPos(pos) == null ||
                    blocks.GetChunkAtBlockPos(pos.UpCopy()) == null) continue;
                var block = blocks.GetBlock(pos, BlockLayersAccess.Solid);
                if (block.Code?.Domain != "game" || !block.Code.Path.StartsWith("soil-", StringComparison.Ordinal)) continue;
                var above = pos.UpCopy();
                var cover = blocks.GetBlock(above, BlockLayersAccess.Solid);
                bool tuft = cover.Code is { Domain: "game" } coverCode &&
                    coverCode.Path.StartsWith("tallgrass-", StringComparison.Ordinal);
                if ((cover.Id != 0 && !tuft) || blocks.GetBlock(above, BlockLayersAccess.Fluid).IsLiquid() ||
                    !api.World.Claims.TryAccess(player, pos, EnumBlockAccessFlags.BuildOrBreak) ||
                    tuft && !api.World.Claims.TryAccess(player, above, EnumBlockAccessFlags.BuildOrBreak)) break;

                int replacement;
                if (block.Variant["grasscoverage"] == "none")
                {
                    soil ??= RustSoils.Resolve(api.World);
                    replacement = soil[api.World.Rand.Next(soil.Length)];
                }
                else
                {
                    var bare = api.World.GetBlock(block.CodeWithVariant("grasscoverage", "none"));
                    if (bare == null) break;
                    replacement = bare.Id;
                }
                blocks.SetBlock(replacement, pos);
                if (tuft) blocks.SetBlock(0, above);
                break;
            }
        }
    }

    private void TryOpen(BlockPos origin, int minRadius, int maxRadius, bool temporary)
    {
        var world = api.World;
        if (world.GetEntityType(RiftCode) is not { } type) return;
        var blocks = world.BlockAccessor;
        for (int attempt = 0; attempt < 24; attempt++)
        {
            double angle = world.Rand.NextDouble() * Math.Tau;
            int distance = world.Rand.Next(minRadius, maxRadius + 1);
            var site = origin.AddCopy((int)Math.Round(Math.Cos(angle) * distance), 0, (int)Math.Round(Math.Sin(angle) * distance));
            if (temporary && PlayerRegionRifts.IsBlocked(api, site)) continue;
            for (int y = 4; y >= -6; y--)
            {
                var feet = site.AddCopy(0, y, 0);
                var floor = feet.DownCopy();
                if (!HasDryClearance(blocks, feet)) continue;
                var position = new Vec3d(feet.X + .5, feet.InternalY + .1, feet.Z + .5);
                if (collision.IsColliding(blocks, new Cuboidf(-1.1f, 0, -1.1f, 1.1f, 3.2f, 1.1f), position, false))
                    continue;
                var rift = world.ClassRegistry.CreateEntity(type);
                rift.Pos.SetPos(feet.X + .5, feet.Y + .1, feet.Z + .5);
                rift.Pos.Dimension = feet.dimension;
                if (temporary) rift.WatchedAttributes.SetLong(ExpiryKey, RetroSystem.Now + 180_000);
                world.SpawnEntity(rift);
                Lightning(position);
                return;
            }
        }
    }

    private static bool HasDryClearance(IBlockAccessor blocks, BlockPos feet)
    {
        var floor = feet.DownCopy();
        if (floor.Y < 0 || feet.Y + 3 >= blocks.MapSizeY ||
            !blocks.IsValidPos(floor) || blocks.GetChunkAtBlockPos(floor) == null ||
            !blocks.GetBlock(floor, BlockLayersAccess.Solid).SideSolid[BlockFacing.UP.Index] ||
            blocks.GetBlock(floor, BlockLayersAccess.Fluid).Id != 0) return false;
        for (int x = -1; x <= 1; x++)
        for (int z = -1; z <= 1; z++)
        for (int y = 0; y <= 3; y++)
        {
            var cell = feet.AddCopy(x, y, z);
            if (!blocks.IsValidPos(cell) || blocks.GetChunkAtBlockPos(cell) == null ||
                blocks.GetBlock(cell, BlockLayersAccess.Fluid).Id != 0) return false;
        }
        return true;
    }

    private void Lightning(Vec3d center)
    {
        for (int burst = 0; burst < 5; burst++)
        {
            api.Event.RegisterCallback(_ =>
            {
                var world = api.World;
                world.PlaySoundAt(Thunder, center.X, center.Y, center.Z, null, true, 34, .65f);
                for (int fork = 0; fork < 3; fork++)
                {
                    double angle = world.Rand.NextDouble() * Math.Tau;
                    for (int segment = 0; segment < 18; segment++)
                    {
                        double offset = segment * .065 + (segment % 2 == 0 ? .18 : 0);
                        var point = center.AddCopy(Math.Cos(angle) * offset, .4 + segment * .34, Math.Sin(angle) * offset);
                        world.SpawnParticles(new SimpleParticleProperties(2, 3, ColorUtil.ToRgba(255, 255, 236, 188),
                            point, point.AddCopy(.12, .25, .12), new Vec3f(), new Vec3f(), .17f, 0f, .1f, .23f,
                            EnumParticleModel.Quad) { LightEmission = ColorUtil.ToRgba(255, 255, 247, 217) });
                    }
                }
            }, 1 + 160 * burst);
        }
    }
}
