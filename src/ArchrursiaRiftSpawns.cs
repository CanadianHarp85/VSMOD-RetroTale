using System.Text.Json;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace RetroTale;

public sealed class ArchrursiaRiftSpawns : ModSystem
{
    private const string SaveKey = "retrotale:archrursia-rift-rolls";
    private static readonly AssetLocation BearCode = new("rustremover", "archrursia");
    private static readonly Cuboidf BearSpace = new(-.98f, 0, -.98f, .98f, 1.8f, .98f);
    private HashSet<RiftRoll> rolled = [];
    private readonly record struct RiftRoll(int Id, double Expires);

    public override void StartServerSide(ICoreServerAPI api)
    {
        if (!api.ModLoader.IsModEnabled("rustremover")) return;
        api.Event.SaveGameLoaded += () =>
        {
            var saved = api.WorldManager.SaveGame.GetData(SaveKey);
            if (saved != null) rolled = JsonSerializer.Deserialize<HashSet<RiftRoll>>(saved) ?? [];
        };
        api.Event.GameWorldSave += () =>
            api.WorldManager.SaveGame.StoreData(SaveKey, JsonSerializer.SerializeToUtf8Bytes(rolled));
        api.Event.RegisterGameTickListener(_ => Tick(api), 4000);
    }

    private void Tick(ICoreServerAPI api)
    {
        var world = api.World;
        var type = world.GetEntityType(BearCode);
        var rifts = api.ModLoader.GetModSystem<ModSystemRifts>();
        if (type == null || rifts == null) return;

        double now = world.Calendar.TotalHours;
        rolled.RemoveWhere(roll => roll.Expires <= now);
        bool storm = api.ModLoader.GetModSystem<RetroSystem>().StormBlocksTransplanar();
        foreach (var rift in rifts.riftsById.Values)
        {
            var roll = new RiftRoll(rift.RiftId, rift.DieAtTotalHours);
            if (roll.Expires <= now || rift.Size <= 0 || rolled.Contains(roll)) continue;

            var pos = new BlockPos(0).SetAndCorrectDimension(rift.Position);
            if (world.BlockAccessor.GetChunkAtBlockPos(pos) == null) continue;
            if (!storm && !ResolutePortalGuardians.HasBeacon(world.BlockAccessor, pos, "unstablebeacon")) continue;
            if (world.CollisionTester.IsColliding(world.BlockAccessor, BearSpace, rift.Position, false)) continue;
            if (!rolled.Add(roll) || world.Rand.Next(50) != 0) continue;

            var bear = world.ClassRegistry.CreateEntity(type);
            bear.Pos.SetPosWithDimension(rift.Position);
            world.SpawnEntity(bear);
        }
    }
}
