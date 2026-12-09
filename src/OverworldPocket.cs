using Manifold.Api.Events;
using Manifold.Api.Worldgen;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace RetroTale;

internal sealed class OverworldPocket : IWorldgenStrategy
{
    private const int Floor = Township.Floor;
    private readonly int seed;
    private readonly string destination;
    private readonly bool arctic, archive, spire, frozenSpire;
    private readonly Site[] sites;
    private readonly Dictionary<(int, int), int> deck = new();
    private readonly List<(CollectibleObject Item, int Max)> loot = [];
    private readonly List<Item> lore = [];
    private int surface, rock, wall, wood, chest, shelf, ice;
    private IWorldAccessor world = null!;

    internal OverworldPocket(int seed, string destination)
    {
        this.seed = seed;
        this.destination = destination;
        arctic = destination == "arctic-kings-valley";
        archive = destination == "silent-archive";
        spire = destination == "brigand-spire";
        frozenSpire = spire && (seed & 1) != 0;
        var random = new Random(seed);
        sites = archive
            ? [Plot(-21, -15, 9, 10, 4), Plot(-8, -21, 10, 9, 5), Plot(10, -16, 10, 10, 4)]
            : arctic
                ? [Plot(-14, -15, 7, 7, 4), Plot(10, -18, 7, 7, 4)]
                : spire
                    ? [Plot(-6, -22, 10, 10, 14), Plot(12, -16, 7, 7, 4), Plot(-20, -15, 7, 7, 4)]
                    : [Plot(-8, -24, 13, 11, 6), Plot(-20, -12, 7, 7, 4), Plot(12, -12, 7, 7, 4)];
        Site Plot(int x, int z, int w, int d, int h) => new(x + random.Next(-2, 3),
            z + random.Next(-2, 3), w + random.Next(2), d + random.Next(2), h);
    }

    internal static bool Supports(string id) =>
        id is "silent-archive" or "brigand-spire" or "chieftains-hold" or "arctic-kings-valley";

    public void OnInitialize(IWorldgenInitContext context)
    {
        world = context.Api.World;
        Block Get(string code) => world.GetBlock(new AssetLocation(code))
            ?? throw new InvalidOperationException($"Missing {destination} block {code}.");
        surface = Get(arctic || frozenSpire ? "game:snowblock" : "game:soil-medium-normal").Id;
        string stone = (seed & 1) == 0 ? "granite" : "andesite";
        rock = Get($"game:rock-{stone}").Id;
        wall = Get($"game:stonebricks-{stone}").Id;
        wood = Get("game:planks-oak-ud").Id;
        chest = Get("game:chest-east").Id;
        ice = arctic ? Get("game:glacierice").Id : 0;
        shelf = archive ? world.Blocks.First(block => block.Code?.Domain == "game" &&
            block.EntityClass == "Bookshelf").Id : 0;
        deck[(0, 0)] = Get(DynamicPlatform.CodeFor("nw").ToString()).Id;
        deck[(1, 0)] = Get(DynamicPlatform.CodeFor("ne").ToString()).Id;
        deck[(0, 1)] = Get(DynamicPlatform.CodeFor("sw").ToString()).Id;
        deck[(1, 1)] = Get(DynamicPlatform.CodeFor("se").ToString()).Id;

        void Add(string code, int max, bool block = false)
        {
            var loc = new AssetLocation(code);
            CollectibleObject? item = block ? world.GetBlock(loc) : world.GetItem(loc);
            loot.Add((item ?? throw new InvalidOperationException($"Missing {destination} loot {code}."), max));
        }
        if (arctic)
        {
            Add("game:glacierice", 12, true);
            Add("game:snowblock", 12, true);
            Add("game:fat", 4);
            Add("game:bushmeat-raw", 5);
        }
        else if (archive)
        {
            lore.AddRange(world.Items.Where(item => item.Code?.Domain == "game" &&
                item.Code.Path.StartsWith("lore-book-aged-", StringComparison.Ordinal)));
            if (lore.Count == 0) throw new InvalidOperationException("Missing Silent Archive lore books.");
            Add("game:paper-parchment", 5);
            Add("game:charcoal", 4);
            Add("game:clearquartz", 6);
        }
        else
        {
            Add("game:ingot-iron", 4);
            Add("game:leather-normal-plain", 4);
            Add("game:arrowhead-iron", 10);
            Add("game:bread-spelt-perfect", 3);
        }
    }

    public void GenerateColumn(IWorldgenChunkContext ctx)
    {
        var pos = new BlockPos(0, 0, 0, ctx.DimensionId);
        for (int x = ctx.ChunkX * 32; x < (ctx.ChunkX + 1) * 32; x++)
        for (int z = ctx.ChunkZ * 32; z < (ctx.ChunkZ + 1) * 32; z++)
        {
            pos.X = x;
            pos.Z = z;
            int dx = x - Township.X, dz = z - Township.Z;
            var site = sites.FirstOrDefault(plot => plot.Contains(dx, dz));
            int ground = site != null ? Floor : Ground(dx, dz);
            void Set(int y, int block) { pos.Y = y; ctx.BlockAccessor.SetBlock(block, pos); }
            for (int y = Floor - 12; y < ground; y++) Set(y, arctic && y > Floor + 3 && y % 5 != 0 ? ice : rock);
            Set(ground, arctic && ground < Floor - 1 ? ice : surface);
            if (deck.TryGetValue((dx, dz), out int part)) Set(Floor + 1, part);
            if (site == null) continue;

            int sx = dx - site.X, sz = dz - site.Z;
            bool edge = sx == 0 || sx == site.Width - 1 || sz == 0 || sz == site.Depth - 1;
            bool doorway = sz == site.Depth - 1 && sx == site.Width / 2;
            Set(Floor, arctic ? ice : wood);
            if (edge)
            {
                for (int h = 1; h <= site.Height; h++)
                    if (!(doorway && h <= 2) && !(h % 4 == 3 && (sx + sz) % 4 == 2))
                        Set(Floor + h, arctic ? ice : wall);
            }
            if (!spire || site.Height < 10) Set(Floor + site.Height + 1, arctic ? ice : wood);
            if (spire && site.Height >= 10)
            {
                if (sx >= 1 && sx <= site.Width - 2 && sz == 1)
                    Set(Floor + sx, wall);
                if (sx > 1 && sz >= 2 && sz <= 3)
                    Set(Floor + site.Width - 2, wood);
            }
            if (sx == 2 && sz == 2) Set(Floor + 1, chest);
            if (archive && sz == 1 && sx >= 2 && sx <= site.Width - 3)
                Set(Floor + 1, shelf);
        }
    }

    internal void Furnish(ColumnGeneratedEventArgs column)
    {
        var acc = column.BlockAccessor;
        foreach (var site in sites)
        {
            var pos = new BlockPos(Township.X + site.X + 2, Floor + 1, Township.Z + site.Z + 2, column.Dimension.InternalId);
            if (InColumn(pos))
            {
                if (acc.GetBlockEntity(pos) == null) acc.SpawnBlockEntity("GenericTypedContainer", pos);
                if (acc.GetBlockEntity(pos) is BlockEntityGenericTypedContainer container)
                {
                    var random = new Random(Hash(pos.X, pos.Z));
                    for (int slot = 0; slot < 4; slot++)
                    {
                        var (item, max) = loot[(slot + random.Next(loot.Count)) % loot.Count];
                        container.Inventory[slot].Itemstack = new ItemStack(item, random.Next(1, max + 1));
                        container.Inventory[slot].MarkDirty();
                    }
                    container.MarkDirty();
                }
            }

            if (!archive) continue;
            for (int sx = 2; sx <= site.Width - 3; sx++)
            {
                var bookcase = new BlockPos(Township.X + site.X + sx, Floor + 1, Township.Z + site.Z + 1, pos.dimension);
                if (!InColumn(bookcase)) continue;
                if (acc.GetBlockEntity(bookcase) == null) acc.SpawnBlockEntity("Bookshelf", bookcase);
                if (acc.GetBlockEntity(bookcase) is not BlockEntityBookshelf books || books.Inventory.Count == 0) continue;
                var random = new Random(Hash(bookcase.X, bookcase.Z));
                var book = new ItemStack(lore[random.Next(lore.Count)]);
                books.Inventory[0].Itemstack = book;
                books.Inventory[0].MarkDirty();
                books.MarkDirty();
            }
        }

        bool InColumn(BlockPos pos) => pos.X >> 5 == column.ChunkX && pos.Z >> 5 == column.ChunkZ;
    }

    internal void SpawnEncounters(int dimension)
    {
        if (archive) return;
        if (arctic)
        {
            Spawn("game:bear-polar-adult-male", 0, -21, 3, true);
            return;
        }
        if (!spire) Spawn("game:trader-male-survivalgoods-temperate", sites[0].X + 4, sites[0].Z + 4, 3, chief: true);
        string climate = frozenSpire ? "cold" : "temperate";
        foreach (var site in sites)
        {
            Spawn($"game:trader-male-treasurehunter-{climate}", site.X + site.Width / 2 + 2, site.Z + site.Depth + 2,
                hide: frozenSpire ? "polar" : "brown");
            Spawn($"game:trader-female-treasurehunter-{climate}", site.X + site.Width / 2 - 2, site.Z + site.Depth + 3,
                hide: frozenSpire ? "black" : "brown");
        }

        void Spawn(string code, int x, int z, float healthMultiplier = 1, bool king = false, bool chief = false, string hide = "brown")
        {
            var type = world.GetEntityType(new AssetLocation(code)) ??
                throw new InvalidOperationException($"Missing {destination} creature {code}.");
            var creature = world.ClassRegistry.CreateEntity(type);
            int y = sites.Any(site => site.Contains(x, z)) ? Floor : Ground(x, z);
            creature.Pos.SetPos(Township.X + x + .5, y + 1.02, Township.Z + z + .5);
            creature.Pos.Dimension = dimension;
            if (king) creature.WatchedAttributes.SetBool(ArcticKingHarvest.Marker, true);
            else
            {
                creature.WatchedAttributes.SetString(BrigandTraders.HideKey, hide);
                creature.WatchedAttributes.SetBool(BrigandTraders.ChiefKey, chief);
            }
            world.SpawnEntity(creature);
            if (healthMultiplier > 1 && creature.GetBehavior<EntityBehaviorHealth>() is { } health)
            {
                health.BaseMaxHealth *= healthMultiplier;
                health.MaxHealth = health.BaseMaxHealth;
                health.Health = health.MaxHealth;
            }
        }
    }


    private int Ground(int x, int z)
    {
        int radius = Math.Max(Math.Abs(x), Math.Abs(z));
        if (radius <= 6) return Floor;
        double wave = Math.Sin((x + (seed & 31)) * .13) * Math.Cos(z * .15);
        int outer = Math.Max(0, radius - 17);
        return arctic
            ? Floor + (int)Math.Round(outer * .74 + 4 * wave) - 3
            : Floor + (int)Math.Round(2 * wave * Math.Min(1, (radius - 6) / 9d));
    }

    private int Hash(int x, int z) => unchecked(seed ^ (x * 73856093) ^ (z * 19349663));

    private sealed record Site(int X, int Z, int Width, int Depth, int Height)
    {
        internal bool Contains(int x, int z) => x >= X && z >= Z && x < X + Width && z < Z + Depth;
    }
}
