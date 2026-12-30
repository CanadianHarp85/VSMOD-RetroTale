using System.Text.Json;
using RetroTale.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace RetroTale;

internal sealed class MycodomSpawns(ICoreServerAPI api)
{
    private static readonly AssetLocation Poison = new("retrotale:mycodom-poison");
    private static readonly AssetLocation Razorback = new("retrotale:royal-razorback-male");
    private SpawnRules rules = null!;
    private SpawnEntry[] entries = [];

    internal void Load()
    {
        var asset = api.Assets.Get(new AssetLocation("retrotale:config/mycodom-spawns.json"));
        rules = JsonSerializer.Deserialize<SpawnRules>(asset.ToText(), new JsonSerializerOptions
            { PropertyNameCaseInsensitive = true }) ?? throw new InvalidOperationException("Missing Mycodom spawn rules.");
        entries = rules.Entries.Where(entry => entry.Code != null && entry.Weight > 0).ToArray();
        if (api.World.GetEntityType(FactionCreatures.Shroomlord) == null || entries.Length == 0 || rules.IntervalMilliseconds < 1000 || rules.Cap < 1 ||
            entries.Any(entry => entry.Cap < 1 || api.World.GetEntityType(new AssetLocation(entry.Code!)) == null) ||
            api.World.GetEntityType(Razorback) == null)
            throw new InvalidOperationException("Invalid Mycodom spawn rules or unknown creature code.");
    }

    internal void Start(System.Func<int, DestinationDefinition?> destinationFor)
    {
        api.Event.RegisterGameTickListener(_ => Tick(destinationFor),
            rules.IntervalMilliseconds);
        api.Event.RegisterGameTickListener(_ => ScatterSpores(destinationFor), 1100);
        api.Event.RegisterGameTickListener(_ => PoisonImmersedEntities(destinationFor), 1000);
    }

    private void PoisonImmersedEntities(System.Func<int, DestinationDefinition?> destinationFor)
    {
        var world = api.World;
        foreach (var entity in world.LoadedEntities.Values)
        {
            if (entity is not EntityAgent { Alive: true, Teleporting: false } ||
                destinationFor(entity.Pos.Dimension)?.Lighting != "violet-dim") continue;
            var pos = entity.Pos.AsBlockPos;
            if (world.BlockAccessor.GetBlock(pos, BlockLayersAccess.Fluid).Code != Poison) continue;
            entity.ReceiveDamage(new DamageSource
            {
                Source = EnumDamageSource.Block,
                Type = EnumDamageType.Poison,
                SourcePos = pos.ToVec3d()
            }, 1);
        }
    }

    private void ScatterSpores(System.Func<int, DestinationDefinition?> destinationFor)
    {
        var world = api.World;
        foreach (var player in world.AllOnlinePlayers)
        {
            if (player.Entity is not { Alive: true } entity ||
                destinationFor(entity.Pos.Dimension) is not { Kind: "fungal", Lighting: "none" or "violet-dim" or "bioluminescent" } home)
                continue;
            bool luminous = home.Lighting == "bioluminescent";
            var pos = entity.Pos;
            var near = new Vec3d(pos.X - 5, pos.InternalY, pos.Z - 5);
            int color = luminous ? ColorUtil.ToRgba(165, 95, 241, 183) : ColorUtil.ToRgba(115, 121, 72, 150);
            var spores = new SimpleParticleProperties(4, 7, color, near, near.AddCopy(10, 3, 10),
                new Vec3f(-.05f, .03f, -.05f), new Vec3f(.05f, .14f, .05f), 2.4f, 0, .028f, .07f,
                EnumParticleModel.Quad)
            {
                LightEmission = luminous ? ColorUtil.ToRgba(255, 95, 241, 183) :
                    home.Lighting == "violet-dim" ? ColorUtil.ToRgba(85, 139, 79, 194) : 0
            };
            world.SpawnParticles(spores);
        }
    }

    private void Tick(System.Func<int, DestinationDefinition?> destinationFor)
    {
        var world = api.World;
        foreach (var group in world.AllOnlinePlayers.Where(player => player.Entity is { Alive: true } &&
                     destinationFor(player.Entity.Pos.Dimension)?.Kind == "fungal").GroupBy(player => player.Entity.Pos.Dimension))
        {
            var population = world.LoadedEntities.Values.Where(entity => entity.Alive && entity.Pos.Dimension == group.Key)
                .GroupBy(entity => entity.Code.ToString()).ToDictionary(species => species.Key, species => species.Count());
            AssetLocation code;
            bool shroomlord = !population.ContainsKey(FactionCreatures.Shroomlord.ToString()) &&
                population.GetValueOrDefault(FactionCreatures.Sod.ToString()) >= 3 && world.Rand.Next(45) == 0;
            if (shroomlord) code = FactionCreatures.Shroomlord;
            else if (destinationFor(group.Key)?.Id == "violet-mycodom" &&
                !population.ContainsKey(Razorback.ToString()) && world.Rand.Next(120) == 0) code = Razorback;
            else
            {
                if (entries.Sum(entry => population.GetValueOrDefault(entry.Code!)) >= rules.Cap) continue;
                var eligible = entries.Where(entry => population.GetValueOrDefault(entry.Code!) < entry.Cap).ToArray();
                if (eligible.Length == 0) continue;
                int roll = world.Rand.Next(eligible.Sum(entry => entry.Weight));
                var chosen = eligible.First(candidate => (roll -= candidate.Weight) < 0);
                // Odds make a species rarer than the lowest weight allows.
                if (chosen.Odds > 1 && world.Rand.Next(chosen.Odds) != 0) continue;
                code = new AssetLocation(chosen.Code!);
            }
            var players = group.ToArray();
            var anchor = players[world.Rand.Next(players.Length)].Entity.Pos;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                double angle = world.Rand.NextDouble() * Math.Tau;
                int radius = world.Rand.Next(10, 23);
                var pos = new BlockPos((int)Math.Floor(anchor.X + Math.Cos(angle) * radius),
                    Township.Floor + 4, (int)Math.Floor(anchor.Z + Math.Sin(angle) * radius), group.Key);
                if (world.BlockAccessor.GetChunkAtBlockPos(pos) == null ||
                    players.Any(player => IsNearSpawn(player.Entity.Pos, pos)))
                    continue;
                if (TrySpawn(code, pos)) break;
            }
        }
    }

    private static bool IsNearSpawn(EntityPos player, BlockPos site)
    {
        double x = player.X - (site.X + .5);
        double z = player.Z - (site.Z + .5);
        return x * x + z * z < 64;
    }

    private bool TrySpawn(AssetLocation code, BlockPos pos)
    {
        var world = api.World;
        var accessor = world.BlockAccessor;
        var floor = pos.DownCopy();
        while (pos.Y > Township.Floor - 4)
        {
            if (accessor.GetChunkAtBlockPos(floor) == null) return false;
            if (accessor.GetBlock(floor, BlockLayersAccess.Solid).CollisionBoxes is { Length: > 0 }) break;
            pos.Y--;
            floor.Y--;
        }
        if (pos.Y <= Township.Floor - 4 || accessor.GetBlock(floor, BlockLayersAccess.Fluid).Id != 0)
            return false;
        var type = world.GetEntityType(code)!;
        int clearance = code == Razorback ? 2 : (int)Math.Ceiling(type.CollisionBoxSize.X / 2 - .5);
        int height = Math.Max(4, (int)Math.Ceiling(type.CollisionBoxSize.Y));
        for (int x = -clearance; x <= clearance; x++)
        for (int z = -clearance; z <= clearance; z++)
        for (int y = 0; y < height; y++)
        {
            var space = pos.AddCopy(x, y, z);
            if (accessor.GetChunkAtBlockPos(space) == null ||
                accessor.GetBlock(space, BlockLayersAccess.Solid).CollisionBoxes is { Length: > 0 } ||
                accessor.GetBlock(space, BlockLayersAccess.Fluid).IsLiquid()) return false;
        }
        var creature = world.ClassRegistry.CreateEntity(type);
        creature.Pos.SetPos(pos.X + .5, pos.Y + .02, pos.Z + .5);
        creature.Pos.Dimension = pos.dimension;
        creature.Pos.Yaw = (float)(world.Rand.NextDouble() * Math.Tau);
        world.SpawnEntity(creature);
        return true;
    }

    private sealed record SpawnRules(int IntervalMilliseconds, int Cap, SpawnEntry[] Entries);
    private sealed record SpawnEntry(string? Code, int Weight, int Cap, int Odds = 1);
}
