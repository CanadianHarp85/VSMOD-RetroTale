using Manifold.Api.Events;
using Manifold.Api.Worldgen;
using RetroTale.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace RetroTale;

internal sealed class DungeonPocket(int seed, DestinationDefinition definition) : IWorldgenStrategy
{
    private readonly DungeonLayout layout = new(seed, definition.Id);
    private readonly Dictionary<(int X, int Z), int> chests = [];
    private readonly List<(string Code, int X, int Z)> ranks = [];
    private readonly List<CollectibleObject> loot = [];
    private readonly Dictionary<string, EntityProperties> entities = new(StringComparer.Ordinal);
    private IWorldAccessor world = null!;
    private int floor, wall, solid, trap, chest, beam;
    private int[] deck = [];
    private bool Workshop => definition.Id == "jonas-workshop";

    public void OnInitialize(IWorldgenInitContext context)
    {
        world = context.Api.World;
        int Block(string code) => world.GetBlock(new AssetLocation(code))?.Id ??
            throw new InvalidOperationException($"Missing dungeon block {code} for {definition.Id}.");
        string rock = definition.Id == "buried-labyrinth" ? "sandstone" : "slate";
        solid = Block($"game:rock-{rock}");
        wall = Block(Workshop ? "game:stonebricks-granite" : $"game:crackedstonebricks-{rock}");
        floor = Block($"game:stonebricks-{rock}");
        trap = Block("retrotale:crumbledungeonfloor");
        chest = Block("game:chest-east");
        beam = Block("game:metal-parts");
        deck = new[] { "nw", "ne", "sw", "se" }.Select(part => Block(DynamicPlatform.CodeFor(part).ToString())).ToArray();

        var roomOrder = layout.Rooms.Skip(1).ToArray();
        for (int i = 0; i < roomOrder.Length; i++)
        {
            var room = roomOrder[i];
            if (i % (Workshop ? 2 : 5) == 1) chests[(room.X + 2, room.Z + 2)] = i;
        }
        if (Workshop)
        {
            for (int i = 0; i < Math.Max(4, definition.MinimumEidolons); i++)
            {
                var room = roomOrder[roomOrder.Length - 1 - i];
                ranks.Add(("game:eidolon-immobilized", room.X, room.Z));
            }
            ranks.Add(("game:bell-normal", 0, -17));
            ranks.Add(("game:locust-bronze", -18, 0));
            ranks.Add(("game:locust-corrupt", 18, 0));
            ranks.Add(("game:shiver-bellhead", 0, 17));
        }
        else
        {
            if (definition.Bulk)
            {
                var finalRoom = roomOrder[^1];
                ranks.Add((EntityBulk.CodeForSpawn.ToString(), finalRoom.X, finalRoom.Z));
            }
            for (int i = 2; i < roomOrder.Length - 1; i += 4)
            {
                var room = roomOrder[i];
                ranks.Add((i % 8 == 2 ? "game:drifter-deep" : "game:shiver-deep", room.X, room.Z));
            }
        }
        foreach (var group in ranks.Select(entry => entry.Code).Distinct(StringComparer.Ordinal))
            entities[group] = world.GetEntityType(new AssetLocation(group)) ??
                throw new InvalidOperationException($"Missing dungeon creature {group}.");

        foreach (string code in Workshop
            ? new[] { "game:ingot-iron", "game:ingot-meteoriciron", "game:ingot-steel", "game:metalplate-iron" }
            : new[] { "game:gear-rusty", "game:ingot-iron", "game:flaxfibers", "game:gear-temporal" })
            loot.Add(world.GetItem(new AssetLocation(code)) ??
                throw new InvalidOperationException($"Missing dungeon loot {code}."));
    }

    public void GenerateColumn(IWorldgenChunkContext ctx)
    {
        var pos = new BlockPos(0, 0, 0, ctx.DimensionId);
        for (int x = ctx.ChunkX * 32; x < (ctx.ChunkX + 1) * 32; x++)
        for (int z = ctx.ChunkZ * 32; z < (ctx.ChunkZ + 1) * 32; z++)
        {
            int dx = x - Township.X, dz = z - Township.Z;
            if (Math.Max(Math.Abs(dx), Math.Abs(dz)) > 32) continue;
            pos.X = x;
            pos.Z = z;
            bool open = layout.Open(dx, dz);
            bool pit = layout.Trap(dx, dz);
            void Set(int relativeY, int id)
            {
                pos.Y = Township.Floor + relativeY;
                ctx.BlockAccessor.SetBlock(id, pos);
            }
            for (int y = -7; y <= -6; y++) Set(y, solid);
            if (!pit)
                for (int y = -5; y < 0; y++) Set(y, solid);
            Set(0, pit ? trap : floor);
            if (!open)
                for (int y = 1; y <= 6; y++) Set(y, wall);
            Set(7, solid);
            Set(8, solid);
            if (dx is 0 or 1 && dz is 0 or 1)
                Set(1, deck[dx + 2 * dz]);
            else if (chests.ContainsKey((dx, dz))) Set(1, chest);
            else if (Workshop && open && dx % 18 == 4 && dz % 17 == 4)
                Set(1, beam);
        }
    }

    internal void Furnish(ColumnGeneratedEventArgs column)
    {
        var acc = column.BlockAccessor;
        foreach (var ((x, z), index) in chests)
        {
            var pos = new BlockPos(Township.X + x, Township.Floor + 1, Township.Z + z, column.Dimension.InternalId);
            if (pos.X >> 5 != column.ChunkX || pos.Z >> 5 != column.ChunkZ) continue;
            if (acc.GetBlockEntity(pos) == null) acc.SpawnBlockEntity("GenericTypedContainer", pos);
            if (acc.GetBlockEntity(pos) is not BlockEntityGenericTypedContainer container) continue;
            var random = new Random(unchecked(seed * 397 + index));
            for (int i = 0; i < 3; i++)
            {
                var item = loot[(index + i + random.Next(loot.Count)) % loot.Count];
                container.Inventory[i].Itemstack = new ItemStack(item, Workshop ? random.Next(1, 4) : 1);
                container.Inventory[i].MarkDirty();
            }
            container.MarkDirty();
        }
    }

    internal void SpawnEncounters(int dimension)
    {
        foreach (var (code, x, z) in ranks)
        {
            var entity = world.ClassRegistry.CreateEntity(entities[code]);
            entity.Pos.SetPos(Township.X + x + .5, Township.Floor + 1.02, Township.Z + z + .5);
            entity.Pos.Dimension = dimension;
            world.SpawnEntity(entity);
        }
    }
}
