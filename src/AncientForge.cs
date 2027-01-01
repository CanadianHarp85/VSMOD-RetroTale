using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;
using Vintagestory.Datastructures;
using Vintagestory.ServerMods;

namespace RetroTale;

/// <summary>
/// Keeps The Ancient Forge on dry, level ground. The ruin itself is a schematic that the game places from worldgen/structures.json,
/// and the game only looks at a few points of the ground under it. Water in the cellars would turn the lava to stone.
/// Once the trees have grown, it clears whatever reaches into the ruin and could catch fire from the lava,
/// and only then lets in the lava and the air. Until that moment solid blocks stand in for them, so that no pond can settle in the pit.
/// With Lost Relics installed, both strongboxes become Ancient Chests.
/// </summary>
public sealed class AncientForgeSite : ModSystem
{
    private const string Group = "retrotale-ancientforge", Fill = "retrotale:ancientforgefill-";
    private IWorldGenBlockAccessor blocks = null!;
    private IWorldAccessor world = null!;

    // The measures of the schematics from tools/gen_ancient_forge.py. The game doesn't say which structure it asks about.
    private const int Long = 25, High = 26, Short = 21, Ground = 12, Margin = 3, Leaves = 6;

    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Server;

    // Before the light is worked out.
    public override double ExecuteOrder() => .5;

    public override void StartServerSide(ICoreServerAPI api)
    {
        api.Event.GetWorldgenBlockAccessor(provider => blocks = provider.GetBlockAccessor(false));
        world = api.World;
        AddCommand(api);
        api.Event.ChunkColumnGeneration(Clear, EnumWorldGenPass.NeighbourSunLightFlood, "standard");
        if (api.ModLoader.GetModSystem<GenStructures>() is { } structures)
            structures.OnPreventSchematicPlaceAt += (blocks, _, area, _) => IsRuin(area) && !Suits(blocks, area);
    }

    private void AddCommand(ICoreServerAPI api) =>
        api.ChatCommands.Create("ancientforge").WithDescription(Lang.Get("retrotale:ancientforge-command")).RequiresPrivilege(Privilege.controlserver).RequiresPlayer()
            .HandleWith(args =>
            {
                var player = args.Caller.Entity.Pos;
                if (player.Dimension != 0) return TextCommandResult.Error(Lang.Get("retrotale:ancientforge-overworld"));
                // Far enough ahead that nobody ends up inside.
                int ground = (int)player.Y - 1;
                var middle = player.XYZ.AheadCopy(Long / 2 + 6 + Rise(ground), 0, player.Yaw).AsBlockPos;
                return Build(api, middle, api.World.Rand.Next(1, 4), api.World.Rand.Next(4))
                    ? TextCommandResult.Success(Lang.Get("retrotale:ancientforge-built")) : TextCommandResult.Error(Lang.Get("retrotale:ancientforge-failed"));
            });

    /// <summary>Puts a ruin around a spot, with its floor level with the ground that a player at this height stands on.
    /// A superflat world has too little ground for the cellars, so there the ruin stands on a hill.</summary>
    internal static bool Build(ICoreServerAPI api, BlockPos middle, int which, int turns)
    {
        string? error = null;
        if (api.Assets.TryGet(new AssetLocation("retrotale", $"worldgen/schematics/surface/ancientforge/ancientforge{which}.json"))?.ToText() is not { } text ||
            BlockSchematic.LoadFromString(text.Replace(Fill + "lava", "game:lava-still-7").Replace(Fill + "air", "game:meta-filler"), ref error) is not { } ruin) return false;
        if (turns > 0) ruin.TransformWhilePacked(api.World, EnumOrigin.BottomCenter, turns * 90);
        var blocks = api.World.GetBlockAccessorBulkUpdate(true, true);
        ruin.Init(blocks);
        int ground = middle.Y - 1;
        var start = new BlockPos(middle.X - ruin.SizeX / 2, Math.Max(1, ground - Ground), middle.Z - ruin.SizeZ / 2, 0);
        if (Rise(ground) > 0) Raise(api, blocks, new Cuboidi(start, start.AddCopy(ruin.SizeX, 0, ruin.SizeZ)));
        // The ground here may hold a pond or an underground lake.
        var wet = new BlockPos(0);
        for (int x = Margin; x < ruin.SizeX - Margin; x++)
        for (int z = Margin; z < ruin.SizeZ - Margin; z++)
        for (int y = 0; y < ruin.SizeY; y++)
            if (api.World.BlockAccessor.GetBlock(wet.Set(start.X + x, start.Y + y, start.Z + z), BlockLayersAccess.Fluid).Id != 0) blocks.SetBlock(0, wet, BlockLayersAccess.Fluid);
        ruin.Place(new SchematicPlacementData(blocks, api.World) { StartPos = start, ReplaceMode = ruin.ReplaceMode, ReplaceMeta = true });
        blocks.Commit();
        ruin.PlaceEntitiesAndBlockEntities(new SchematicPlacementData(api.World.BlockAccessor, api.World) { StartPos = start, ReplaceBlockEntities = true });
        var area = new Cuboidi(start, start.AddCopy(ruin.SizeX, Ground, ruin.SizeZ));
        var at = new BlockPos(0);
        for (int x = area.X1; x < area.X2; x++)
        for (int z = area.Z1; z < area.Z2; z++)
        for (int y = area.Y1; y < area.Y2; y++)
            if (api.World.BlockAccessor.GetBlock(at.Set(x, y, z)) is AncientStrongbox box) box.BecomeRelicChest(api.World, api.World.BlockAccessor, at);
        // The doors worked out their boxes when they were placed, before they were told which way they open.
        foreach (uint index in ruin.BlockEntities.Keys)
            api.World.BlockAccessor.GetBlockEntity(at.Set(start.X + (int)(index & 0x3FF), start.Y + (int)((index >> 20) & 0x3FF), start.Z + (int)((index >> 10) & 0x3FF)))?
                .GetBehavior<BEBehaviorTrapDoor>()?.Initialize(api, null);
        return true;
    }

    private static int Rise(int ground) => Math.Max(0, 1 + Ground - ground);

    /// <summary>Heaps up soil around the cellars, in steps of one block so that it can be climbed from every side.</summary>
    private static void Raise(ICoreServerAPI api, IBulkBlockAccessor blocks, Cuboidi area)
    {
        int soil = api.World.GetBlock(new AssetLocation("game:soil-medium-none"))!.Id, grass = api.World.GetBlock(new AssetLocation("game:soil-medium-normal"))!.Id;
        int top = area.Y1 + Ground;
        var at = new BlockPos(0);
        for (int x = area.X1 - top; x < area.X2 + top; x++)
        for (int z = area.Z1 - top; z < area.Z2 + top; z++)
        {
            int away = Math.Max(Math.Max(area.X1 - x, x - area.X2 + 1), Math.Max(area.Z1 - z, z - area.Z2 + 1));
            int height = top - Math.Max(0, away);
            for (int y = api.World.BlockAccessor.GetTerrainMapheightAt(at.Set(x, 0, z)) + 1; y <= height; y++) blocks.SetBlock(y == height ? grass : soil, at.Set(x, y, z));
        }
    }

    private void Clear(IChunkColumnGenerateRequest request)
    {
        int left = request.ChunkX * 32, front = request.ChunkZ * 32;
        // A ruin belongs to the region in which it starts, which can be the one before this.
        int size = blocks.RegionSize;
        var regions = new[] { left / size, (left - Long) / size }.Distinct().SelectMany(x => new[] { front / size, (front - Long) / size }.Distinct(), (x, z) => blocks.GetMapRegion(x, z));
        foreach (var ruin in regions.Where(region => region != null).SelectMany(region => region.GeneratedStructures))
        {
            if (ruin.Group != Group) continue;
            var area = ruin.Location;
            int x1 = Math.Max(left, area.X1 + Margin), x2 = Math.Min(left + 32, area.X2 - Margin);
            int z1 = Math.Max(front, area.Z1 + Margin), z2 = Math.Min(front + 32, area.Z2 - Margin);
            if (x1 >= x2 || z1 >= z2) continue;
            blocks.BeginColumn();
            int lava = Id("game:lava-still-7"), laterLava = Id(Fill + "lava"), laterAir = Id(Fill + "air");
            var at = new BlockPos(0);
            for (int x = x1; x < x2; x++)
            for (int z = z1; z < z2; z++)
            for (int y = area.Y1; y <= area.Y1 + Ground + Leaves; y++)
            {
                var block = blocks.GetBlock(at.Set(x, y, z));
                // A spring can start in the blocks that stand in for the air.
                bool inside = x > area.X1 + Margin && x < area.X2 - Margin - 1 && z > area.Z1 + Margin && z < area.Z2 - Margin - 1;
                if (inside && blocks.GetBlock(at, BlockLayersAccess.Fluid).Id != 0) blocks.SetBlock(0, at, BlockLayersAccess.Fluid);
                if (block.Id == laterLava)
                {
                    blocks.SetBlock(0, at);
                    blocks.SetBlock(lava, at, BlockLayersAccess.Fluid);
                }
                else if (block is AncientStrongbox box) box.BecomeRelicChest(world, blocks, at);
                else if (block.Id == laterAir || block.CombustibleProps != null) blocks.SetBlock(0, at);
            }
        }

        int Id(string code) => world.GetBlock(new AssetLocation(code))!.Id;
    }

    private static bool IsRuin(Cuboidi area) => area.SizeY == High && (area.SizeX, area.SizeZ) is (Long, Short) or (Short, Long);

    private static bool Suits(IBlockAccessor blocks, Cuboidi area)
    {
        int floor = area.Y1 + Ground;
        var at = new BlockPos(0);
        for (int x = area.X1; x < area.X2; x++)
        for (int z = area.Z1; z < area.Z2; z++)
        {
            int ground = blocks.GetTerrainMapheightAt(at.Set(x, 0, z));
            if (ground < floor - 2 || ground > floor + 4) return false;
            for (int y = area.Y1; y <= floor + 4; y++)
                if (blocks.GetBlock(at.Set(x, y, z), BlockLayersAccess.Fluid).Id != 0) return false;
        }
        return true;
    }
}

/// <summary>
/// The crushed chests in The Ancient Forge, for worlds without Lost Relics. What they hold is in its block file, under attributes.loot.
/// Items of mods that aren't installed are left out.
/// </summary>
public sealed class AncientStrongbox : Block
{
    /// <summary>Puts an Ancient Chest from Lost Relics in this box's place, if that mod is there. The chest picks its own relic.</summary>
    internal void BecomeRelicChest(IWorldAccessor world, IBlockAccessor blocks, BlockPos at)
    {
        if (world.GetBlock(new AssetLocation("lostrelics", "ancientchest-" + Variant["side"])) is not { EntityClass: { } entity } chest) return;
        blocks.SetBlock(chest.Id, at);
        if (blocks.GetBlockEntity(at) == null) blocks.SpawnBlockEntity(entity, at);
        // Its lid opens away from the wall behind it.
        if (blocks.GetBlockEntity(at) is BlockEntityGenericTypedContainer container)
            container.MeshAngle = (Variant["side"] switch { "east" => 90, "north" => 180, "west" => 270, _ => 0 }) * GameMath.DEG2RAD;
    }

    public override ItemStack[] GetDrops(IWorldAccessor world, BlockPos pos, IPlayer byPlayer, float dropQuantityMultiplier = 1)
    {
        var loot = Attributes["loot"];
        var drops = new List<ItemStack>();
        foreach (JsonObject metal in loot["metal"].AsArray() ?? [])
            if (world.Rand.NextDouble() < metal["chance"].AsDouble(1))
                Add(metal["code"].AsString(), world.Rand.Next(metal["min"].AsInt(1), metal["max"].AsInt(1) + 1));
        var manuals = (loot["manuals"].AsArray<string>() ?? []).Where(code => Find(code) != null).ToArray();
        if (manuals.Length > 0 && world.Rand.NextDouble() < loot["manualChance"].AsDouble()) Add(manuals[world.Rand.Next(manuals.Length)], 1);
        return drops.ToArray();

        Item? Find(string code) => world.GetItem(new AssetLocation(code));
        void Add(string code, int count)
        {
            if (Find(code) is { } item) drops.Add(new ItemStack(item, count));
        }
    }
}
