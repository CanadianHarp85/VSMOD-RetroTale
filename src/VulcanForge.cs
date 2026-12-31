using System.Text.Json;
using HarmonyLib;
using Manifold.Api.Server;
using Manifold.Api.Transitions;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace RetroTale;

/// <summary>
/// The Vulcan Forge is one lasting place shared by everyone in a world, reached with the Tongs of Lemnos from Lost Relics.
/// It keeps its own travel records, because it has no link, no time limit and no Dynamic Transplanar of its own.
/// </summary>
internal sealed class VulcanForge : IDisposable
{
    internal static readonly AssetLocation Code = new("retrotale", "vulcan_forge");
    internal static readonly AssetLocation Tongs = new("lostrelics", "tongsoflemnos");
    internal static readonly AssetLocation Hammer = new("lostrelics", "hephaestushammer");
    internal static readonly AssetLocation[] Relics = [Tongs, Hammer];
    internal const string DestinationId = "vulcan-forge";
    /// <summary>Holds the forge's dimension number while a player is inside, so client code can recognise the place.</summary>
    internal const string InsideKey = "retrotaleVulcanForge";
    private const string SaveKey = "retrotale-vulcan-forge-v1";
    private const int HoldMilliseconds = 3000, AbyssY = Township.Floor - 46;

    private sealed record Visit(double X, double Y, double Z, int Dimension, float Yaw, bool Leaving = false);
    private sealed class State
    {
        public bool Created { get; set; }
        public bool Unlocked { get; set; }
        /// <summary>The Dynamic Transplanar each player last used to come here.</summary>
        public Dictionary<string, int[]> Docks { get; set; } = [];
        public Dictionary<string, Visit> Visits { get; set; } = [];
        /// <summary>Dropped Tongs that still have to reach their owner.</summary>
        public Dictionary<string, List<string>> Owed { get; set; } = [];
    }

    private sealed class Hold
    {
        internal long Since, Arrived, Retry, Loading;
        internal int Slot, Hurt;
        internal bool Spent;
    }

    private readonly ICoreServerAPI api;
    private readonly IManifoldServer manifold;
    private readonly System.Func<int, bool> isDestination;
    private readonly long tick;
    private readonly Dictionary<string, Hold> holds = [];
    private State state = new();
    private VulcanVolcano? volcano;

    internal int Dimension { get; private set; } = -1;
    internal bool Unlocked => state.Unlocked;
    internal static bool IsRelic(ItemStack? stack) => stack != null && Relics.Contains(stack.Collectible.Code);
    internal static bool HoldsBothRelics(IPlayer player) =>
        player.InventoryManager.ActiveHotbarSlot?.Itemstack?.Collectible.Code == Hammer &&
        player.InventoryManager.OffhandHotbarSlot?.Itemstack?.Collectible.Code == Tongs;

    internal VulcanForge(ICoreServerAPI api, IManifoldServer manifold, System.Func<int, bool> isDestination)
    {
        this.api = api;
        this.manifold = manifold;
        this.isDestination = isDestination;
        api.Event.SaveGameLoaded += () =>
        {
            if (api.WorldManager.SaveGame.GetData(SaveKey) is { } data) state = JsonSerializer.Deserialize<State>(data) ?? new();
        };
        api.Event.GameWorldSave += Save;
        api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, () => { if (state.Created) Register(); });
        api.Event.CanPlaceOrBreakBlock += MayBuild;
        api.Event.OnTrySpawnEntity += MaySpawn;
        api.Event.OnEntitySpawn += OnSpawned;
        api.Event.PlayerDeath += (player, _) => { if (Holds(player.Entity.Pos.Dimension)) Leave(player); };
        api.Event.PlayerLeave += player => holds.Remove(player.PlayerUID);
        tick = api.Event.RegisterGameTickListener(_ => Tick(), 100);
        AddCommand();
    }

    public void Dispose()
    {
        api.Event.CanPlaceOrBreakBlock -= MayBuild;
        api.Event.OnTrySpawnEntity -= MaySpawn;
        api.Event.OnEntitySpawn -= OnSpawned;
        api.Event.UnregisterGameTickListener(tick);
    }

    internal bool Holds(int dimension) => Dimension > 0 && dimension == Dimension;

    private void Save() => api.WorldManager.SaveGame.StoreData(SaveKey, JsonSerializer.SerializeToUtf8Bytes(state));

    private BlockPos Arrival => new(Township.X, Township.Floor + 1, Township.Z, Dimension);

    internal void Furnish(Manifold.Api.Events.ColumnGeneratedEventArgs column) => volcano?.Furnish(column);

    private void Register()
    {
        volcano = new VulcanVolcano();
        manifold.Registry.Define(Code).Persistent().WithWorldgen(volcano)
            .WithFixedSpawn(new BlockPos(Township.X, Township.Floor + 1, Township.Z, 0))
            .WithGenerationRadius(4).WithRespawnBehavior(RespawnBehavior.Overworld).Create();
        Dimension = manifold.Registry.Get(Code)!.InternalId;
        if (state.Created) return;
        state.Created = true;
        Save();
    }

    /// <summary>Opens the forge if this world has never used it, and makes sure the house is loaded and burning.</summary>
    private void Prepare()
    {
        if (Dimension < 0) Register();
        manifold.GenerateRegion(Code, Arrival);
        if (state.Unlocked) return;
        foreach (var (x, y, z, _) in VulcanVolcano.Fixtures())
            Kindle(api.World, new BlockPos(Township.X + x, Township.Floor + y, Township.Z + z, Dimension));
    }

    /// <summary>Lights a forge that has run out of coal, and gives a bare furnace its crucible.</summary>
    internal static void Kindle(IWorldAccessor world, BlockPos pos)
    {
        if (world.BlockAccessor.GetBlockEntity(pos) is BlockEntityForge { FuelLevel: < 2 } forge)
        {
            forge.FuelSlot.Itemstack = new ItemStack(world.GetItem(new AssetLocation("game:ore-bituminouscoal")), 5);
            forge.TryIgnite();
            forge.MarkDirty();
        }
        else if (world.BlockAccessor.GetBlockEntity(pos) is MoltenFurnace { Untouched: true } furnace) furnace.AddCrucible();
    }

    // ---- Travel ----

    private void Tick()
    {
        long now = api.World.ElapsedMilliseconds;
        foreach (var player in api.World.AllOnlinePlayers.OfType<IServerPlayer>())
        {
            if (player.ConnectionState != EnumClientState.Playing || player.Entity is not { Alive: true } entity) continue;
            string uid = player.PlayerUID;
            if (!holds.TryGetValue(uid, out var hold)) holds[uid] = hold = new();
            bool inside = Holds(entity.Pos.Dimension);
            if (state.Owed.ContainsKey(uid)) Repay(player);
            if (state.Visits.TryGetValue(uid, out var visit))
            {
                if (visit.Leaving) { DriveReturn(player, visit, hold, now); continue; }
                // Some other power took the player away.
                if (!inside && !entity.Teleporting && now - hold.Arrived > 15000)
                {
                    state.Visits.Remove(uid);
                    Save();
                }
            }
            if (inside && entity.Pos.Y < AbyssY && !entity.Teleporting)
            {
                Tell(player, "retrotale:vulcan-abyss");
                Leave(player);
                continue;
            }
            Gesture(player, entity, hold, inside, now);
        }
    }

    private void Gesture(IServerPlayer player, EntityPlayer entity, Hold hold, bool inside, long now)
    {
        var inventory = player.InventoryManager;
        bool tongs = inventory.ActiveHotbarSlot?.Itemstack?.Collectible.Code == Tongs && entity.Controls.Sneak;
        bool seated = inside && entity.Controls.FloorSitting && entity.OnGround && OnDeck(entity);
        bool dial = state.Unlocked && !inside && entity.Controls.Sneak && HoldsBothRelics(player);
        int hurt = entity.WatchedAttributes.GetInt("onHurtCounter");
        if (!tongs && !seated && !dial) { hold.Since = 0; hold.Spent = false; return; }
        if (hold.Spent || entity.Teleporting) return;
        if (hold.Since == 0 || hold.Slot != inventory.ActiveHotbarSlotNumber || hold.Hurt != hurt)
        {
            (hold.Since, hold.Slot, hold.Hurt) = (now, inventory.ActiveHotbarSlotNumber, hurt);
            return;
        }
        double part = (now - hold.Since) / (double)HoldMilliseconds;
        if (tongs || dial) Embers(entity, part);
        if (part < 1) return;
        (hold.Since, hold.Spent) = (0, true);
        if (dial) DialFromAfar(player);
        else if (inside) Leave(player);
        else if (isDestination(entity.Pos.Dimension)) Tell(player, "retrotale:vulcan-refused");
        else Enter(player);
    }

    private bool OnDeck(EntityPlayer entity)
    {
        var feet = new BlockPos((int)Math.Floor(entity.Pos.X), (int)Math.Floor(entity.Pos.Y - .05), (int)Math.Floor(entity.Pos.Z), entity.Pos.Dimension);
        return api.World.BlockAccessor.GetBlock(feet) is DynamicPlatform && DynamicPlatform.OnSurface(feet.Y, entity.Pos.Y);
    }

    private void Embers(EntityPlayer entity, double part)
    {
        var at = new Vec3d(entity.Pos.X, entity.Pos.InternalY, entity.Pos.Z);
        double turn = part * 9;
        for (int i = 0; i < 3; i++)
        {
            double angle = turn + i * Math.Tau / 3, reach = 1.1 - .7 * part;
            var from = at.AddCopy(Math.Cos(angle) * reach, .1 + 1.7 * part, Math.Sin(angle) * reach);
            api.World.SpawnParticles(new SimpleParticleProperties(2, 1, ColorUtil.ToRgba(255, 255, 150, 50), from, from.AddCopy(.06, .06, .06),
                new Vec3f(-.1f, .2f, -.1f), new Vec3f(.1f, .7f, .1f), .7f, -.02f, .15f, .3f, EnumParticleModel.Quad) { VertexFlags = 200 });
        }
    }

    /// <summary>
    /// Travel through a Dynamic Transplanar. The first trip uses up its sixteen items and makes the forge permanent for the whole world.
    /// The relics go back to the traveler either way.
    /// </summary>
    internal void EnterThrough(IServerPlayer player, FocusEntity focus)
    {
        bool founding = !focus.ForgeDialed;
        if (!founding && !state.Unlocked) return;
        var spent = founding ? focus.SpendForgeFocus() : default;
        if (!Enter(player, founding ? "retrotale:vulcan-founded" : "retrotale:vulcan-arrival-permanent"))
        {
            if (founding) focus.RestoreForgeFocus(spent);
            return;
        }
        state.Docks[player.PlayerUID] = [focus.Pos.X, focus.Pos.Y, focus.Pos.Z, focus.Pos.dimension];
        if (founding)
        {
            state.Unlocked = true;
            if (!state.Owed.TryGetValue(player.PlayerUID, out var owed)) state.Owed[player.PlayerUID] = owed = [];
            owed.AddRange(spent.Relics.Select(relic => Convert.ToBase64String(relic.ToBytes())));
        }
        Save();
    }

    /// <summary>Selects the forge on the player's own Transplanar, wherever they are.</summary>
    private void DialFromAfar(IServerPlayer player)
    {
        if (!state.Docks.TryGetValue(player.PlayerUID, out var dock)) { Tell(player, "retrotale:vulcan-dt-unknown"); return; }
        var pos = new BlockPos(dock[0], dock[1], dock[2], dock[3]);
        api.WorldManager.LoadChunkColumnPriority(pos.X >> 5, pos.Z >> 5, new ChunkLoadOptions
        {
            OnLoaded = () => api.Event.EnqueueMainThreadTask(() =>
            {
                if (player.ConnectionState != EnumClientState.Playing) return;
                if (api.World.BlockAccessor.GetBlockEntity(pos) is FocusEntity { IsDynamic: true } focus) focus.DialForge(player);
                else Tell(player, "retrotale:vulcan-dt-unknown");
            }, "retrotale-vulcan-dial")
        });
    }

    internal bool Enter(IServerPlayer player, string? message = null)
    {
        string uid = player.PlayerUID;
        var pos = player.Entity.Pos;
        var before = state.Visits.GetValueOrDefault(uid);
        try
        {
            Prepare();
            state.Visits[uid] = new Visit(pos.X, pos.Y, pos.Z, pos.Dimension, pos.Yaw);
            if (holds.TryGetValue(uid, out var hold)) hold.Arrived = api.World.ElapsedMilliseconds;
            if (manifold.Transitions.TryTeleportPlayer(player, Code, new TransitionOptions { OverridePosition = state.Unlocked ? Landing(Arrival.UpCopy()) : Arrival.UpCopy() }))
            {
                Save();
                Tell(player, message ?? (state.Unlocked ? "retrotale:vulcan-arrival-permanent" : "retrotale:vulcan-arrival"));
                return true;
            }
        }
        catch (Exception error)
        {
            api.Logger.Error("[retrotale] Could not open the Vulcan Forge: {0}", error);
        }
        if (before == null) state.Visits.Remove(uid); else state.Visits[uid] = before;
        Tell(player, "retrotale:notice-link-failed");
        return false;
    }

    /// <summary>Sends a player back to where they came from. After a death this waits until they are alive again.</summary>
    internal void Leave(IServerPlayer player)
    {
        var spawn = api.World.DefaultSpawnPosition;
        var visit = state.Visits.GetValueOrDefault(player.PlayerUID) ?? new Visit(spawn.X, spawn.Y, spawn.Z, 0, 0);
        state.Visits[player.PlayerUID] = visit with { Leaving = true };
        if (holds.TryGetValue(player.PlayerUID, out var hold)) (hold.Retry, hold.Loading) = (0, 0);
        Save();
    }

    private void DriveReturn(IServerPlayer player, Visit visit, Hold hold, long now)
    {
        var entity = player.Entity;
        if (entity.Teleporting) return;
        var pos = entity.Pos;
        if (pos.Dimension == visit.Dimension && Math.Abs(pos.X - visit.X) < 4 && Math.Abs(pos.Z - visit.Z) < 4 && Math.Abs(pos.Y - visit.Y) < 24)
        {
            state.Visits.Remove(player.PlayerUID);
            Save();
            // Landings are whole blocks. On a Transplanar or a half block the feet belong a little higher.
            if (visit.Y - pos.Y is > .01 and < 1) entity.TeleportToDouble(pos.X, visit.Y + (double)pos.Dimension * BlockPos.DimensionBoundary, pos.Z);
            return;
        }
        if (now < hold.Retry) return;
        hold.Retry = now + 4000;
        var target = manifold.Registry.GetByInternalId(visit.Dimension);
        var origin = new BlockPos((int)Math.Floor(visit.X), (int)Math.Floor(visit.Y + .01), (int)Math.Floor(visit.Z), visit.Dimension);
        void Go()
        {
            if (state.Visits.GetValueOrDefault(player.PlayerUID) != visit || player.Entity is not { Alive: true, Teleporting: false } live) return;
            var landing = Landing(origin);
            // The way down was no fall, so the ground must not hurt.
            live.PositionBeforeFalling.Set(landing.X + .5, landing.Y, landing.Z + .5);
            live.Pos.Motion.Set(0, 0, 0);
            if (live.Pos.Dimension == visit.Dimension) live.TeleportToDouble(landing.X + .5, landing.InternalY, landing.Z + .5);
            else manifold.Transitions.TryTeleportPlayer(player, target?.Code ?? new AssetLocation("manifold", "overworld"),
                new TransitionOptions { OverridePosition = landing, Yaw = visit.Yaw });
        }
        if (visit.Dimension != 0) { Go(); return; }
        api.WorldManager.LoadChunkColumnPriority(origin.X - 1 >> 5, origin.Z - 1 >> 5, origin.X + 1 >> 5, origin.Z + 1 >> 5,
            new ChunkLoadOptions { OnLoaded = () => api.Event.EnqueueMainThreadTask(Go, "retrotale-vulcan-return") });
    }

    /// <summary>The spot a player left from, or the nearest free space above it if something was built there.</summary>
    private BlockPos Landing(BlockPos origin)
    {
        var accessor = api.World.BlockAccessor;
        bool Free(BlockPos at) => accessor.GetBlock(at, BlockLayersAccess.Solid).GetCollisionBoxes(accessor, at) is not { Length: > 0 } &&
            accessor.GetBlock(at, BlockLayersAccess.Fluid).BlockMaterial != EnumBlockMaterial.Lava;
        // Half blocks and paths have a collision box in the same block as the player's feet.
        for (int up = 0; up < 24; up++)
            if ((up == 0 || Free(origin.UpCopy(up))) && Free(origin.UpCopy(up + 1))) return origin.UpCopy(up);
        return origin;
    }

    // ---- The Tongs never stay behind ----

    private void OnSpawned(Entity entity)
    {
        if (!Holds(entity.Pos.Dimension)) return;
        // Dress stands and dummies are creatures to the game, but furniture to anyone who lives here.
        if (state.Unlocked && entity is EntityAgent && entity.Code.Path is { } path &&
            (path.Contains("armorstand") || path.Contains("mannequin") || path.Contains("dummy"))) return;
        if (entity is EntityAgent and not EntityPlayer) { Remove(entity); return; }
        if (entity is not EntityItem item || item.Itemstack?.Collectible.Code != Tongs) return;
        api.Event.RegisterCallback(_ =>
        {
            if (!item.Alive || item.Itemstack == null) return;
            string? owner = item.ByPlayerUid ?? api.World.NearestPlayer(item.Pos.X, item.Pos.InternalY, item.Pos.Z)?.PlayerUID;
            if (owner == null) return;
            if (!state.Owed.TryGetValue(owner, out var owed)) state.Owed[owner] = owed = [];
            owed.Add(Convert.ToBase64String(item.Itemstack.ToBytes()));
            Remove(item);
            Save();
        }, 700);
    }

    private void Remove(Entity entity) => api.Event.EnqueueMainThreadTask(
        () => api.World.DespawnEntity(entity, new EntityDespawnData { Reason = EnumDespawnReason.Removed }), "retrotale-vulcan-despawn");

    private void Repay(IServerPlayer player)
    {
        var owed = state.Owed[player.PlayerUID];
        while (owed.Count > 0)
        {
            var stack = new ItemStack(Convert.FromBase64String(owed[^1]));
            if (stack.ResolveBlockOrItem(api.World) && !player.InventoryManager.TryGiveItemstack(stack, true)) return;
            owed.RemoveAt(owed.Count - 1);
        }
        state.Owed.Remove(player.PlayerUID);
        Save();
        Tell(player, "retrotale:vulcan-tongs");
    }

    // ---- Protection ----

    private bool MaySpawn(IBlockAccessor accessor, ref EntityProperties properties, Vec3d position, long herd) =>
        !Holds(new BlockPos(0).SetAndCorrectDimension(position).dimension);

    /// <summary>
    /// Until the forge is permanent only molds can be placed and picked up. Afterwards everything can change except the red bloomeries
    /// and the Molten Furnace, because nothing could replace them. Creative players may always change anything.
    /// </summary>
    private bool MayBuild(IServerPlayer player, BlockSelection selection, out string claimant)
    {
        claimant = "custommessage-vulcanforge";
        if (selection?.Position is not { } pos || !Holds(pos.dimension) || player.WorldData.CurrentGameMode == EnumGameMode.Creative) return true;
        var there = api.World.BlockAccessor.GetBlock(pos);
        if (state.Unlocked)
        {
            claimant = "custommessage-vulcanfixture";
            return there is not (BlockVulcanBloomery or BlockVulcanChimney or BlockMoltenFurnace);
        }
        return there is BlockIngotMold or BlockToolMold ||
            there.Replaceable >= 6000 && player.InventoryManager.ActiveHotbarSlot?.Itemstack?.Block is BlockIngotMold or BlockToolMold;
    }

    // ---- Command for building by hand ----

    private void AddCommand()
    {
        var parsers = api.ChatCommands.Parsers;
        api.ChatCommands.Create("vulcanforge").WithDescription(Lang.Get("retrotale:vulcan-command")).RequiresPrivilege(Privilege.controlserver).RequiresPlayer()
            .HandleWith(args =>
            {
                var player = (IServerPlayer)args.Caller.Player;
                if (Holds(player.Entity.Pos.Dimension)) Leave(player);
                else if (isDestination(player.Entity.Pos.Dimension)) return TextCommandResult.Error(Lang.Get("retrotale:vulcan-refused"));
                else if (!Enter(player)) return TextCommandResult.Error(Lang.Get("retrotale:notice-link-failed"));
                return TextCommandResult.Success();
            })
            .BeginSubCommand("export").WithDescription(Lang.Get("retrotale:vulcan-command-export")).HandleWith(_ => Export()).EndSubCommand()
            .BeginSubCommand("reset").WithDescription(Lang.Get("retrotale:vulcan-command-reset")).WithArgs(parsers.OptionalWord("confirm")).HandleWith(args => Reset(args[0] as string)).EndSubCommand();
    }

    /// <summary>Writes the shelf and everything on it to a schematic file.</summary>
    internal TextCommandResult Export()
    {
        if (Dimension < 0) return TextCommandResult.Error(Lang.Get("retrotale:vulcan-unused"));
        var from = new BlockPos(Township.X - 30, Township.Floor - 5, Township.Z - 16, Dimension);
        var to = new BlockPos(Township.X + 31, Township.Floor + 31, Township.Z + 41, Dimension);
        var schematic = new BlockSchematic();
        schematic.AddArea(api.World, from, to);
        schematic.Pack(api.World, from);
        string folder = api.GetOrCreateDataPath("RetroTale"), file = System.IO.Path.Combine(folder, "vulcanforge.json");
        return schematic.Save(file) is { } error ? TextCommandResult.Error(error) : TextCommandResult.Success(Lang.Get("retrotale:vulcan-exported", file));
    }

    /// <summary>Forgets the forge, so the next visit builds it fresh.</summary>
    internal TextCommandResult Reset(string? confirm)
    {
        if (Dimension < 0) return TextCommandResult.Error(Lang.Get("retrotale:vulcan-unused"));
        if (confirm != "confirm") return TextCommandResult.Success(Lang.Get("retrotale:vulcan-reset-ask"));
        if (manifold.GetPlayersIn(Code).Count > 0) return TextCommandResult.Error(Lang.Get("retrotale:vulcan-reset-occupied"));
        var left = api.World.LoadedEntities.Values.Where(entity => entity is not EntityPlayer && Holds(entity.Pos.Dimension)).ToArray();
        api.ChatCommands.ExecuteUnparsed($"/manifold purge {Code}", new TextCommandCallingArgs
            { Caller = new Caller { Type = EnumCallerType.Console, CallerPrivileges = [Privilege.controlserver] } });
        if (manifold.Registry.Get(Code) != null) return TextCommandResult.Error(Lang.Get("retrotale:vulcan-reset-occupied"));
        foreach (var entity in left) Remove(entity);
        Dimension = -1;
        (state.Created, state.Unlocked) = (false, false);
        state.Docks.Clear();
        Save();
        return TextCommandResult.Success(Lang.Get("retrotale:vulcan-reset-done"));
    }

    private static void Tell(IServerPlayer player, string key) =>
        player.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(player.LanguageCode, key), EnumChatType.Notification);
}

/// <summary>Client side of the Vulcan Forge: a sun that never sets, smoke over the vents and a rumble underfoot.</summary>
internal sealed class VulcanSunset : IDisposable
{
    internal const int SkyMode = 5;
    private static readonly Vec3f sun = new Vec3f(.3f, .17f, .94f).Normalize();
    private static ICoreClientAPI? client;
    private readonly Harmony patch = new("retrotale.vulcan-sunset");
    private readonly ICoreClientAPI api;
    private readonly long tick;
    private ILoadedSound? rumble;

    internal VulcanSunset(ICoreClientAPI api)
    {
        client = this.api = api;
        if (AccessTools.DeclaredMethod(AccessTools.TypeByName("Vintagestory.Client.NoObf.ClientGameCalendar"), "Update") is { } update)
            patch.Patch(update, postfix: new HarmonyMethod(typeof(VulcanSunset), nameof(AfterCalendar)));
        else api.Logger.Warning("[retrotale] The Vulcan Forge will follow the ordinary sun: the calendar was not found.");
        tick = api.Event.RegisterGameTickListener(_ => Tick(), 150);
    }

    internal static bool Inside(Entity? entity) => entity != null && entity.Pos.Dimension > 0 &&
        entity.WatchedAttributes.GetInt(VulcanForge.InsideKey, -1) == entity.Pos.Dimension;

    private static void AfterCalendar(ref float ___dayLight, Vec3f ___sunColor, Vec3f ___reflectColor, Vec3f ___SunPosition, Vec3f ___SunPositionNormalized)
    {
        if (!Inside(client?.World?.Player?.Entity)) return;
        ___dayLight = .85f;
        ___sunColor.Set(1f, .66f, .42f);
        ___reflectColor.Set(1f, .56f, .4f);
        ___SunPositionNormalized.Set(sun);
        ___SunPosition.Set(sun.X * 50, sun.Y * 50, sun.Z * 50);
    }

    private void Tick()
    {
        var player = api.World?.Player?.Entity;
        if (!Inside(player))
        {
            rumble?.FadeOutAndStop(1);
            rumble = null;
            return;
        }
        if (rumble == null)
        {
            rumble = api.World!.LoadSound(new SoundParams
            {
                Location = new AssetLocation("game:sounds/weather/tracks/verylowtremble.ogg"), ShouldLoop = true, RelativePosition = true,
                DisposeOnFinish = false, SoundType = EnumSoundType.Ambient, Volume = .7f
            });
            rumble?.Start();
        }
        foreach (var (x, z) in VulcanVolcano.Vents) Smoke(player!, x + .5, 3, z + .5, .3, 2.2f, 1);
        Smoke(player!, -2.5, 16, VulcanVolcano.HouseZ + 11.5, .2, 1.6f, 1);
        Smoke(player!, 3.5, 16, VulcanVolcano.HouseZ + 11.5, .2, 1.6f, 1);
        Smoke(player!, .5, 32, -39.5, 7, 6, 3);
    }

    private void Smoke(EntityPlayer player, double x, double y, double z, double spread, float size, int count)
    {
        var at = new Vec3d(Township.X + x, Township.Floor + y + player.Pos.Dimension * (double)BlockPos.DimensionBoundary, Township.Z + z);
        var smoke = new SimpleParticleProperties(count, 0, ColorUtil.ToRgba(110, 60, 56, 62), at.AddCopy(-spread, 0, -spread), at.AddCopy(spread, .2, spread),
            new Vec3f(-.15f, .8f, -.15f), new Vec3f(.35f, 1.5f, .15f), 4, 0, size * .5f, size, EnumParticleModel.Quad)
        {
            SelfPropelled = true, WithTerrainCollision = false,
            OpacityEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -110), SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, size * .5f)
        };
        api.World.SpawnParticles(smoke);
        if (api.World.Rand.Next(4) != 0) return;
        api.World.SpawnParticles(new SimpleParticleProperties(1, 1, ColorUtil.ToRgba(255, 255, 170, 60), at.AddCopy(-spread, -.4, -spread), at.AddCopy(spread, 0, spread),
            new Vec3f(-.6f, 2, -.6f), new Vec3f(.6f, 5, .6f), 1.4f, .7f, .15f, .35f, EnumParticleModel.Cube) { VertexFlags = 220, WithTerrainCollision = false });
    }

    public void Dispose()
    {
        client = null;
        patch.UnpatchAll(patch.Id);
        api.Event.UnregisterGameTickListener(tick);
        rumble?.Dispose();
    }
}
