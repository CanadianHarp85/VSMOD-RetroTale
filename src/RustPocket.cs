using Manifold.Api.Events;
using Manifold.Api.Worldgen;
using RetroTale.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace RetroTale;

internal sealed class RustPocket(int seed, DestinationDefinition definition) : IWorldgenStrategy
{
    private readonly RustLayout layout = new(seed, definition.Id);
    private readonly List<(string Code, int X, int Y, int Z)> encounters = [];
    private readonly Dictionary<string, EntityProperties> creatures = new(StringComparer.Ordinal);
    private IWorldAccessor world = null!;
    private int basalt, dark, cracked, gravel, chest;
    private int shrine;
    private const int ShrineX = 23;
    private int ShrineZ => layout.HollowRoute(ShrineX) + 4;
    private int[] deck = [];
    private int[] degradedSoils = [];
    private Item[] loot = [];
    private (int X, int Y, int Z) treasure;
    private bool Tower => definition.Id == "twisted-spire";
    private bool Hollow => definition.Id == "hollow-of-rust";
    private static readonly string[] Hostiles =
        ["game:drifter-corrupt", "game:drifter-nightmare", "game:shiver-nightmare", "game:bowtorn-nightmare",
         "game:locust-corrupt", "game:bell-normal"];

    public void OnInitialize(IWorldgenInitContext context)
    {
        world = context.Api.World;
        int Block(string code) => world.GetBlock(new AssetLocation(code))?.Id ??
            throw new InvalidOperationException($"Missing Rustworld block {code}.");
        if (Hollow) shrine = Block("retrotale:rottenshrine");
        basalt = Block("game:rock-basalt");
        dark = Block("game:stonebricks-basalt");
        cracked = Block("game:crackedstonebricks-basalt");
        gravel = Block("game:gravel-basalt");
        degradedSoils = RustSoils.Resolve(world);
        chest = Block("game:chest-east");
        deck = new[] { "nw", "ne", "sw", "se" }.Select(part => Block(DynamicPlatform.CodeFor(part).ToString())).ToArray();
        loot = new[] { "game:ingot-iron", "game:ingot-meteoriciron", "game:ingot-steel", "game:gear-temporal" }
            .Select(code => world.GetItem(new AssetLocation(code)) ??
                throw new InvalidOperationException($"Missing Rustworld loot {code}.")).ToArray();

        if (Tower)
        {
            treasure = (RustLayout.TowerX - 3, RustLayout.TowerTop + 1, RustLayout.TowerZ + 3);
            encounters.Add(("game:eidolon-immobilized", RustLayout.TowerX, RustLayout.TowerTop + 1, RustLayout.TowerZ));
            encounters.Add(("game:locust-corrupt", -18, 1, -7));
            encounters.Add(("game:shiver-nightmare", 7, 1 + layout.FloorAt(7, -27), -27));
        }
        else if (Hollow)
        {
            treasure = (34, 1, layout.HollowRoute(34) + 3);
            encounters.Add((EntityBulk.CodeForSpawn.ToString(), 32, 1, layout.HollowRoute(32)));
            int[] sites = [-33, -26, -21, -15, 15, 21, 26];
            for (int i = 0; i < sites.Length; i++)
            {
                int x = sites[i];
                encounters.Add((Hostiles[i % Hostiles.Length], x, 1, layout.HollowRoute(x)));
            }
        }
        else
        {
            treasure = (5, 1, -12);
            encounters.Add((EntityBulk.CodeForSpawn.ToString(), 0, 1, -9));
            if (world.GetEntityType(new AssetLocation("rustremover:archrursia")) != null)
            {
                const int x = 28, z = 24;
                encounters.Add(("rustremover:archrursia", x, layout.FloorAt(x, z) + Corruption(x, z) + 1, z));
            }
            for (int x = -120; x <= 120; x += 16)
            for (int z = -120; z <= 120; z += 16)
            {
                uint hash = layout.Hash(x, z);
                int px = x + (int)(hash % 9) - 4, pz = z + (int)((hash >> 7) % 9) - 4;
                if (!layout.Inside(px, pz) || px * px + pz * pz < 24 * 24) continue;
                int y = layout.FloorAt(px, pz);
                if (Corruption(px, pz) != 0) continue;
                encounters.Add((Hostiles[hash % (uint)Hostiles.Length], px, y + 1, pz));
            }
        }
        foreach (string code in encounters.Select(entry => entry.Code).Distinct(StringComparer.Ordinal))
            creatures[code] = world.GetEntityType(new AssetLocation(code)) ??
                throw new InvalidOperationException($"Missing Rustworld creature {code}.");
    }

    public void GenerateColumn(IWorldgenChunkContext ctx)
    {
        var pos = new BlockPos(0, 0, 0, ctx.DimensionId);
        for (int x = ctx.ChunkX * 32; x < (ctx.ChunkX + 1) * 32; x++)
        for (int z = ctx.ChunkZ * 32; z < (ctx.ChunkZ + 1) * 32; z++)
        {
            int dx = x - Township.X, dz = z - Township.Z;
            if (!layout.Inside(dx, dz)) continue;
            pos.X = x;
            pos.Z = z;
            int y = Hollow ? 0 : layout.FloorAt(dx, dz);
            void Set(int height, int id)
            {
                pos.Y = Township.Floor + height;
                ctx.BlockAccessor.SetBlock(id, pos);
            }
            for (int depth = -5; depth < y; depth++) Set(depth, basalt);
            uint roll = layout.Hash(dx, dz);
            uint patch = layout.Hash((int)Math.Floor(dx / 5d), (int)Math.Floor(dz / 5d));
            if (!Hollow || layout.HollowOpen(dx, dz))
                Set(y, roll % 9 == 1 ? gravel : patch % 5 == 0 ? basalt : degradedSoils[(patch >> 9) % degradedSoils.Length]);
            else Set(y, basalt);
            if (Hollow)
            {
                int ceiling = 9 + (int)(layout.Hash(dx / 4, dz / 4) % 4);
                if (!layout.HollowOpen(dx, dz))
                    for (int height = 1; height < ceiling; height++) Set(height, basalt);
                for (int height = ceiling; height < ceiling + 3; height++) Set(height, basalt);
            }
            else if (Tower) BuildTower(dx, dz, Set);
            else if (RustLayout.DiscSanctum(dx, dz)) BuildSanctum(dx, dz, Set);
            else
                for (int height = 1; height <= Corruption(dx, dz); height++) Set(y + height, cracked);

            if (dx is 0 or 1 && dz is 0 or 1) Set(1, deck[dx + dz * 2]);
            else if (Hollow && dx == ShrineX && dz == ShrineZ) Set(1, shrine);
            else if (dx == treasure.X && dz == treasure.Z) Set(treasure.Y, chest);
        }
    }

    private void BuildTower(int x, int z, Action<int, int> set)
    {
        int dx = x - RustLayout.TowerX, dz = z - RustLayout.TowerZ;
        int distance = Math.Max(Math.Abs(dx), Math.Abs(dz));
        int ramp = RustLayout.Ramp(x, z);
        if (ramp > 0) set(ramp, cracked);
        if (distance <= 7)
        {
            for (int height = 1; height < RustLayout.TowerTop; height++)
            {
                int width = 6 + (height / 5 % 2);
                if (distance == width && (height % 5 < 2 || dx % 3 != 0 && dz % 3 != 0)) set(height, dark);
            }
            set(RustLayout.TowerTop, dark);
            if (distance == 7 && (dx + dz) % 2 == 0) set(RustLayout.TowerTop + 1, cracked);
        }
    }

    private void BuildSanctum(int x, int z, Action<int, int> set)
    {
        set(0, dark);
        bool wall = Math.Abs(x) == 9 || Math.Abs(z + 8) == 8;
        for (int y = 1; y <= 7; y++)
            if (wall && !(z == 0 && x is >= -2 and <= 2 && y <= 5)) set(y, y % 3 == 0 ? cracked : dark);
        set(8, basalt);
    }

    private int Corruption(int x, int z)
    {
        uint hash = layout.Hash(x, z);
        return Math.Max(Math.Abs(x), Math.Abs(z)) > 12 && hash % 92 == 0 ? 2 + (int)(hash % 4) : 0;
    }

    internal void SpawnEncounters(int dimension)
    {
        foreach (var (code, x, y, z) in encounters)
        {
            var entity = world.ClassRegistry.CreateEntity(creatures[code]);
            entity.Pos.SetPos(Township.X + x + .5, Township.Floor + y + .02, Township.Z + z + .5);
            entity.Pos.Dimension = dimension;
            world.SpawnEntity(entity);
        }
    }

    internal void Furnish(ColumnGeneratedEventArgs column)
    {
        if (Hollow)
        {
            var shrinePos = new BlockPos(Township.X + ShrineX, Township.Floor + 1, Township.Z + ShrineZ,
                column.Dimension.InternalId);
            if (shrinePos.X >> 5 == column.ChunkX && shrinePos.Z >> 5 == column.ChunkZ &&
                column.BlockAccessor.GetBlock(shrinePos).Id == shrine && column.BlockAccessor.GetBlockEntity(shrinePos) == null)
                column.BlockAccessor.SpawnBlockEntity(CombatShrineEntity.ClassName, shrinePos);
        }
        var pos = new BlockPos(Township.X + treasure.X, Township.Floor + treasure.Y, Township.Z + treasure.Z,
            column.Dimension.InternalId);
        if (pos.X >> 5 != column.ChunkX || pos.Z >> 5 != column.ChunkZ) return;
        var acc = column.BlockAccessor;
        if (acc.GetBlockEntity(pos) == null) acc.SpawnBlockEntity("GenericTypedContainer", pos);
        if (acc.GetBlockEntity(pos) is not BlockEntityGenericTypedContainer container) return;
        var roll = new Random(seed);
        for (int i = 0; i < loot.Length; i++)
        {
            container.Inventory[i].Itemstack = new ItemStack(loot[i], roll.Next(1, 4));
            container.Inventory[i].MarkDirty();
        }
        container.MarkDirty();
    }
}
