using Manifold.Api.Events;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using System.Text.Json;
using Manifold.Api.Server;
using Manifold.Api.Transitions;
using RetroTale.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace RetroTale;

public sealed partial class RetroSystem : ModSystem
{
    private static readonly AssetLocation TownshipCode = new("retrotale", "township");
    private static readonly AssetLocation PlatformCode = new("retrotale", "transplanar");
    private static readonly AssetLocation PadCode = new("retrotale", "returnpad");
    private static readonly AssetLocation Overworld = new("manifold", "overworld");
    private const string Channel = "retrotale-countdown";
    private SystemTemporalStability? temporalStability;
    private Func<bool>? resoluteStormActive;
    private IServerNetworkChannel clockChannel = null!;
    private CountdownHud? hud;
    private ClientAtlasWorkaround? atlasWorkaround;
    private VioletSkyRenderer? violetSky;
    private ResoluteGlow? resoluteGlow;
    private AvaloyReturn? avaloyReturn;
    private VoidGravity? voidGravity;
    private VoidEncounters? voidEncounters;
    private VoidVisuals? voidVisuals;
    private MazeMap? mazeMap;
    private VulcanSunset? vulcanSunset;
    internal VulcanForge? Vulcan { get; private set; }
    private ClocheLights? clocheLights;
    private readonly Dictionary<string, (long Sync, long Trace)> lastClock = new();
    private readonly Dictionary<string, (object Ticket, long Deadline)> loadingReturn = new();
    private readonly Dictionary<string, long> retryReturnAt = new();
    private const string SaveKey = "retrotale-visits-v1";
    private const string WearKey = "retrotale-wear-v2";
    private const string InstanceKey = "retrotale-instances-v1";
    private Dictionary<Guid, bool> extractionWear = new();
    private Dictionary<Guid, DestinationInstance> instances = new();
    private DestinationInstances instanceRegistry = null!;
    private long nextCleanup;
    private long nextGlow;
    private readonly Dictionary<BlockPos, (long Until, string Tint)> interference = new();
    private readonly Dictionary<string, (Guid Link, long Deadline)> closePrompts = new();
    private readonly Dictionary<Guid, long> originLoadRequests = new();
    private readonly Dictionary<Guid, long> endpointLoadRequests = new();
    private static readonly Guid ReturnSession = new("853c2610-3db7-434b-b4d5-cb04458b6782");
    private ICoreServerAPI api = null!;
    private IManifoldServer manifold = null!;
    private int township;
    private TownshipDeath? death;
    private ArcticKingHarvest? arcticKingHarvest;
    private BrigandTraders? brigandTraders;
    private bool generated;
    private Dictionary<string, ReturnVisit> visits = new();
    private readonly Dictionary<string, SneakTracker> trackers = new();
    private readonly HashSet<string> mustStand = new();
    internal const string InstabilityKey = "retrotale-resolute-instability";
    internal const string GearRestrictedDimension = "retrotale-gear-restricted-dimension";
    internal const string StandUpKey = "retrotale-standup";
    internal DestinationCatalog Destinations { get; private set; } = null!;
    internal static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    public override double ExecuteOrder() => 1.1;

    public override void AssetsLoaded(ICoreAPI core)
    {
        Destinations = new DestinationCatalog(core);
        Destinations.Load();
    }

    public override void AssetsFinalize(ICoreAPI core)
    {
        Destinations.ValidateAssets();
        Directive.PopulateCreative(core.World, Destinations);
    }
    public override void Start(ICoreAPI core)
    {
        resoluteGlow = new ResoluteGlow();
        voidGravity = new VoidGravity(core, IsVoidDimension,
            dimension => instanceRegistry != null && DestinationFor(dimension)?.Kind is "void" or "rustworld");
        brigandTraders = new BrigandTraders();
        // The Normal phase (StartClientSide) follows texture atlas startup.
        if (core.Side == EnumAppSide.Client) ConfigureClientAtlas();
        core.RegisterBlockClass("RetroTalePlatform", typeof(Platform));
        core.RegisterBlockClass("RetroTaleCrumblyFloor", typeof(CrumblyFloor));
        core.RegisterBlockClass("RetroTaleAppleFoliage", typeof(SkytedelAppleFoliage));
        core.RegisterBlockClass("RetroTaleEternityStone", typeof(EternityStone));
        core.RegisterBlockClass("RetroTaleQuinceLeaves", typeof(QuinceLeaves));
        core.RegisterBlockClass("RetroTaleQuinceSeed", typeof(QuinceSeed));
        core.RegisterBlockClass("RetroTaleDevronsWeed", typeof(DevronsWeed));
        core.RegisterBlockEntityClass("RetroTaleAncientAnvilStand", typeof(AncientAnvilStandEntity));
        core.RegisterBlockEntityClass("RetroTaleBlackPine", typeof(BlackPine));
        core.RegisterBlockEntityClass("RetroTaleQuinceSapling", typeof(QuinceSapling));
        core.RegisterBlockClass("RetroTaleDynamicPlatform", typeof(DynamicPlatform));
        core.RegisterItemClass("RetroTaleDirective", typeof(Directive));
        core.RegisterBlockEntityClass("RetroTaleFocus", typeof(FocusEntity));
        core.RegisterBlockEntityClass("RetroTaleTangleMycelium", typeof(TangleMycelium));
        core.RegisterEntity("RetroTaleWitness", typeof(EntityWitness));
        core.RegisterEntity("RetroTaleHeist", typeof(EntityHeist));
        core.RegisterEntity("RetroTaleCrumb", typeof(EntityCrumb));
        core.RegisterEntity("RetroTaleCrumbGloop", typeof(EntityCrumbGloop));
        core.RegisterEntity("RetroTaleBulk", typeof(EntityBulk));
        core.RegisterEntity("RetroTaleJuxtiel", typeof(EntityJuxtiel));
        core.RegisterEntity("RetroTaleRitualFist", typeof(EntityRitualFist));
        core.RegisterEntity("RetroTaleKuleyda", typeof(EntityKuleyda));
        core.RegisterEntity("RetroTaleOozek", typeof(EntityOozek));
        core.RegisterEntity("RetroTalePonder", typeof(EntityPonder));
        core.RegisterEntity("RetroTaleGlirt", typeof(EntityGlirt));
        core.RegisterEntity("RetroTaleSod", typeof(EntitySod));
        core.RegisterEntity("RetroTaleFwick", typeof(EntityFwick));
        core.RegisterEntity("RetroTaleReishin", typeof(EntityReishin));
        core.RegisterEntity("RetroTaleSpinyTiollic", typeof(EntitySpinyTiollic));
        core.RegisterEntity("RetroTaleGiantBat", typeof(EntityGiantBat));
        core.RegisterEntity("RetroTaleViore", typeof(EntityViore));
        core.RegisterEntity("RetroTaleEmbergloss", typeof(EntityEmbergloss));
        core.RegisterEntity("RetroTaleLycuv", typeof(EntityLycuv));
        core.RegisterItemClass("RetroTaleMutantFactor", typeof(ItemMutantFactor));
        core.RegisterBlockClass("RetroTaleVoidbramble", typeof(BlockVoidbramble));
        core.RegisterEntity("RetroTaleThrownViore", typeof(EntityThrownViore));
        core.RegisterEntity("RetroTaleOrelet", typeof(EntityOrelet));
        core.RegisterEntity("RetroTaleGeomonger", typeof(EntityGeomonger));
        core.RegisterEntity("RetroTaleCrysomar", typeof(EntityCrysomar));
        core.RegisterEntity("RetroTaleCrystalGrowth", typeof(CrystalGrowth));
        core.RegisterBlockClass("RetroTaleVulcanBloomery", typeof(BlockVulcanBloomery));
        core.RegisterBlockEntityClass("RetroTaleVulcanBloomery", typeof(VulcanBloomery));
        core.RegisterBlockClass("RetroTaleVulcanChimney", typeof(BlockVulcanChimney));
        core.RegisterBlockClass("RetroTaleMoltenFurnace", typeof(BlockMoltenFurnace));
        core.RegisterBlockEntityClass("RetroTaleMoltenFurnace", typeof(MoltenFurnace));
        core.RegisterBlockClass("RetroTaleAncientStrongbox", typeof(AncientStrongbox));
        core.RegisterBlockClass("RetroTaleAncientAnvilStand", typeof(AncientAnvilStand));
        core.RegisterItemClass("RetroTaleMoltenTempest", typeof(MoltenTempest));
        core.RegisterItemClass("RetroTaleSilverTitanium", typeof(SilverTitanium));
        core.RegisterItemClass("RetroTaleMirrorShield", typeof(MirrorShield));
        core.RegisterEntity("RetroTaleLightningBolt", typeof(EntityLightningBolt));
        core.RegisterItemClass("RetroTaleDirtySlime", typeof(DirtySlime));
    }

    private void ConfigureClientAtlas()
    {
        try
        {
            atlasWorkaround = new ClientAtlasWorkaround();
            Mod.Logger.Notification("Using the main-thread texture-atlas mipmap path for this client session.");
        }
        catch (Exception ex)
        {
            Mod.Logger.Warning("Could not select the main-thread texture-atlas path. Disable Faster Loading in Vintage Story if atlas loading crashes. {0}", ex.Message);
        }
    }

    public override void StartClientSide(ICoreClientAPI capi)
    {
        voidVisuals = new VoidVisuals(capi);
        mazeMap = new MazeMap(capi, Destinations);
        vulcanSunset = new VulcanSunset(capi);
        violetSky = new VioletSkyRenderer(capi, Mod.Logger);
        clocheLights = new ClocheLights(capi);
        var channel = capi.Network.RegisterChannel(Channel).RegisterMessageType<CountdownPacket>()
            .RegisterMessageType<ClocheLightPacket>().RegisterMessageType<AnvilStrikePacket>();
        AncientAnvil.StartClient(capi, channel);
        channel.SetMessageHandler<ClocheLightPacket>(clocheLights.Refresh);
        channel.SetMessageHandler<CountdownPacket>(packet =>
        {
            if (hud == null && packet.DeadlineUnixMs == 0) return;
            if (hud == null)
            {
                hud = new CountdownHud(capi);
                capi.Gui.RegisterDialog(hud);
            }
            hud.Update(packet);
        });
        int lastStandUp = int.MinValue;
        capi.Event.RegisterGameTickListener(_ =>
        {
            var me = capi.World.Player?.Entity;
            if (me == null) return;
            int seq = me.WatchedAttributes.GetInt(StandUpKey);
            if (lastStandUp != int.MinValue && seq != lastStandUp && me.Controls.FloorSitting)
                me.Controls.FloorSitting = false;
            lastStandUp = seq;
        }, 100);
        capi.Event.LeaveWorld += () =>
        {
            hud?.TryClose();
            hud?.Dispose();
            hud = null;
        };
    }

    public override void StartServerSide(ICoreServerAPI sapi)
    {
        api = sapi;
        sapi.Event.ServerRunPhase(EnumServerRunPhase.RunGame, () =>
        {
            temporalStability = sapi.ModLoader.GetModSystem<SystemTemporalStability>();
            var resolute = sapi.ModLoader.Systems.FirstOrDefault(system =>
                system.GetType().Name == "ResoluteStormSystem" && system.Mod.Info.ModID == "standresolute");
            if (resolute?.GetType().GetProperty("StormActive",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic)?.GetMethod is { ReturnType: var type } getter && type == typeof(bool))
                resoluteStormActive = getter.CreateDelegate<Func<bool>>(resolute);
            greatHand = GreatHandLink(sapi);
        });
        avaloyReturn = new AvaloyReturn(sapi);
        clockChannel = sapi.Network.RegisterChannel(Channel).RegisterMessageType<CountdownPacket>()
            .RegisterMessageType<ClocheLightPacket>().RegisterMessageType<AnvilStrikePacket>();
        manifold = sapi.GetManifoldServer(this) ?? throw new InvalidOperationException("RetroTale requires Manifold 0.6.1.");
        sapi.Event.DidPlaceBlock += OnInstabilityPlaced;
        var sanzuRifts = new SanzuRifts(sapi, this);
        sapi.Event.DidPlaceBlock += sanzuRifts.OnSpikePlacement;
        sapi.Event.RegisterGameTickListener(_ => sanzuRifts.Tick(), 350);
        var encounters = new VoidEncounters(sapi, DestinationFor);
        voidEncounters = encounters;
        instanceRegistry = new DestinationInstances(sapi, manifold, Destinations, encounters);
        Vulcan = new VulcanForge(sapi, manifold, IsDestination);
        AncientAnvil.StartServer(sapi, clockChannel, Vulcan, IsDestination);
        var worldgen = new Township();
        var discLight = new DiscLight(api);
        api.Event.RegisterGameTickListener(_ => discLight.Resend(), 400);
        manifold.Registry.ColumnGenerated += (_, column) =>
        {
            if (column.Dimension.Code == TownshipCode) worldgen.StockChest(column);
            else if (column.Dimension.Code == VulcanForge.Code)
            {
                Vulcan.Furnish(column);
                discLight.Light(column.ChunkX, column.ChunkZ, column.Dimension.InternalId);
            }
            else if (InstanceFor(column.Dimension.InternalId) is { } active)
            {
                switch (instanceRegistry.Strategy(active.Link.Id))
                {
                    case Township town: town.StockChest(column); break;
                    case OverworldPocket pocket: pocket.Furnish(column); break;
                    case DesertedValley valley: valley.Furnish(column); break;
                    case VoidPocket pocket: pocket.Furnish(column); break;
                    case DungeonPocket dungeon: dungeon.Furnish(column); break;
                    case RustPocket rust: rust.Furnish(column); break;
                    case Skytedel city: city.InitializeGardens(column); break;
                    case ResolutePocket pocket: pocket.Furnish(column); break;
                    case DiscTerrain terrain:
                        terrain.Furnish(column);
                        discLight.Light(column.ChunkX, column.ChunkZ, column.Dimension.InternalId);
                        break;
                }
            }
        };
        township = manifold.Registry.Define(TownshipCode).WithWorldgen(worldgen)
            .WithFixedSpawn(new BlockPos(Township.X, Township.Floor + 1, Township.Z, 0))
            .WithGenerationRadius(1).WithRespawnBehavior(RespawnBehavior.Overworld).RegisterStatic().InternalId;
        death = new TownshipDeath((dimension, damage) => Vulcan?.Holds(dimension) == true || Destinations.RetainInventory &&
            DestinationFor(dimension) is { } destination &&
            (destination.Kind != "void" || damage?.Source != EnumDamageSource.Void));
        var mycodomSpawns = new MycodomSpawns(api);
        arcticKingHarvest = new ArcticKingHarvest();
        manifold.Transitions.PlayerEntered += OnEnteredDimension;
        api.Event.PlayerDeath += (player, _) =>
        {
            if (!IsDestination(player.Entity.Pos.Dimension)) return;
            if (visits.TryGetValue(player.PlayerUID, out var record))
                BeginReturn(player, record, ReturnReason.Death);
            else
                Trace(player, "death with no saved DT anchor", null);
        };
        api.Event.PlayerNowPlaying += player =>
        {
            UpdateVioletSky(player, player.Entity.Pos.Dimension);
            string uid = player.PlayerUID;
            lastClock.Remove(uid);
            Trace(player, "now-playing", visits.GetValueOrDefault(uid));
        };
        api.Event.SaveGameLoaded += () =>
        {
            var data = api.WorldManager.SaveGame.GetData(SaveKey);
            if (data != null) visits = JsonSerializer.Deserialize<Dictionary<string, ReturnVisit>>(data) ?? new();
            var wear = api.WorldManager.SaveGame.GetData(WearKey);
            if (wear != null) extractionWear = JsonSerializer.Deserialize<Dictionary<Guid, bool>>(wear) ?? new();
            var links = api.WorldManager.SaveGame.GetData(InstanceKey);
            if (links != null) instances = JsonSerializer.Deserialize<Dictionary<Guid, DestinationInstance>>(links) ?? new();
            Mod.Logger.Notification("[visit debug] Loaded {0} visitor records", visits.Count);
        };
        api.Event.GameWorldSave += SaveVisits;
        api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, () =>
        {
            mycodomSpawns.Load();
            mycodomSpawns.Start(DestinationFor);
            new DiscSpawns(api, DestinationFor).Start();
            encounters.Start();
            foreach (var instance in instances.Values) instanceRegistry.Register(instance);
            api.Event.RegisterGameTickListener(_ => instanceRegistry.RepairMycodomPools(), 2000);
            foreach (var (code, id) in instanceRegistry.OwnedDimensions().ToArray())
                if (!instances.ContainsKey(id) && !visits.Values.Any(visit => visit.LinkId == id))
                    instanceRegistry.TryPurge(code, id);
        });
        api.Event.PlayerLeave += player =>
        {
            string uid = player.PlayerUID;
            trackers.Remove(uid);
            lastClock.Remove(uid);
            loadingReturn.Remove(uid);
            retryReturnAt.Remove(uid);
            closePrompts.Remove(uid);
            mustStand.Remove(uid);
            if (visits.TryGetValue(uid, out var disconnected)) Trace(player, "disconnect; record retained", disconnected);
        };
        api.Event.RegisterGameTickListener(Tick, 50);
        api.ChatCommands.Create("retrotale").RequiresPrivilege(Privilege.chat).RequiresPlayer()
            .WithArgs(api.ChatCommands.Parsers.Word("action"))
            .HandleWith(args =>
            {
                if (args.Caller.Player is not IServerPlayer player) return TextCommandResult.Error(Lang.Get("retrotale:notice-link-select"));
                var instance = InstanceFor(player.Entity.Pos.Dimension);
                var selection = player.CurrentBlockSelection;
                if (instance == null && selection != null && api.World.BlockAccessor.GetBlock(selection.Position) is DynamicPlatform part)
                {
                    var focus = part.GetFocus(api.World.BlockAccessor, selection.Position);
                    if (focus?.LinkId is Guid id) instance = instances.GetValueOrDefault(id);
                }
                if (instance == null) return TextCommandResult.Error(Lang.Get("retrotale:notice-link-select"));
                return args[0] switch
                {
                    "seed" => TextCommandResult.Success(Lang.Get("retrotale:notice-seed", instance.Link.Seed)),
                    "closelink" when player.HasPrivilege(Privilege.controlserver) && CloseUntimed(instance) =>
                        TextCommandResult.Success(Lang.Get("retrotale:notice-link-closed")),
                    _ => TextCommandResult.Error(Lang.Get("retrotale:notice-link-close-refused"))
                };
            });
    }

    public override void Dispose()
    {
        if (manifold != null) manifold.Transitions.PlayerEntered -= OnEnteredDimension;
        death?.Dispose();
        avaloyReturn?.Dispose();
        violetSky?.Dispose();
        resoluteGlow?.Dispose();
        voidGravity?.Dispose();
        voidEncounters?.Dispose();
        voidVisuals?.Dispose();
        mazeMap?.Dispose();
        vulcanSunset?.Dispose();
        Vulcan?.Dispose();
        clocheLights?.Dispose();
        arcticKingHarvest?.Dispose();
        brigandTraders?.Dispose();
        atlasWorkaround?.Dispose();
        hud?.Dispose();
    }

    /// <summary>Makes the player arrive standing and disarms travel until they stand up.</summary>
    private void StandUp(IServerPlayer player)
    {
        mustStand.Add(player.PlayerUID);
        trackers.GetValueOrDefault(player.PlayerUID)?.Reset();
        if (player.Entity is not { } entity) return;
        entity.WatchedAttributes.SetInt(StandUpKey, entity.WatchedAttributes.GetInt(StandUpKey) + 1);
        entity.WatchedAttributes.MarkPathDirty(StandUpKey);
    }

    private void OnEnteredDimension(object? sender, PlayerEnteredDimensionEventArgs e)
    {
        var player = e.Player;
        string uid = player.PlayerUID;
        UpdateVioletSky(player, e.TargetDimension.InternalId);
        StandUp(player);
        if (IsDestination(e.TargetDimension.InternalId))
        {
            if (visits.TryGetValue(uid, out var arrival))
            {
                Trace(player, "arrival committed", arrival);
                SetClock(player, arrival.Deadline);
                var destination = DestinationFor(e.TargetDimension.InternalId);
                var notice = !Destinations.RetainInventory ? null :
                    destination?.Kind == "void" ? "retrotale:notice-entry" :
                    arrival.Deadline == long.MaxValue ? "retrotale:notice-untimed" : "retrotale:notice-entry-retain";
                if (notice != null) Tell(player, Lang.Get(notice));
            }
            return;
        }
        if (!IsDestination(e.SourceDimension.InternalId)) return;
        SetClock(player, 0);
        lastClock.Remove(uid);
        if (!visits.TryGetValue(uid, out var visit)) return;
        visits[uid] = visit.Begin(e.IsRespawn ? ReturnReason.Death : ReturnReason.Pad);
        SaveVisits();
        Trace(player, $"Manifold departure event respawn={e.IsRespawn} target={e.TargetDimension.InternalId}/{e.TargetPosition.X}/{e.TargetPosition.Y}/{e.TargetPosition.Z}; awaiting actual arrival", visits[uid]);
    }
    private void UpdateVioletSky(IServerPlayer player, int dimension)
    {
        var destination = DestinationFor(dimension);
        bool isVoid = destination?.Kind == "void";
        var watched = player.Entity.WatchedAttributes;
        if (destination?.Kind == "resolute") watched.SetLong(ResoluteGlow.UntilKey, long.MaxValue);
        else if (watched.GetLong(ResoluteGlow.UntilKey) == long.MaxValue)
            watched.SetLong(ResoluteGlow.UntilKey, Now + ResoluteGlow.AfterVisitMilliseconds);
        player.Entity.WatchedAttributes.SetInt(GearRestrictedDimension,
            destination?.Kind is "resolute" or "rustworld" ? dimension : -1);
        if (destination?.Kind != "resolute") player.Entity.WatchedAttributes.SetBool(InstabilityKey, false);
        int skyMode = destination?.Kind == "resolute"
            ? destination.Id == "evergrowth" ? 2 : 3
            : isVoid ? 1 : Vulcan?.Holds(dimension) == true ? VulcanSunset.SkyMode : 0;
        watched.SetInt(VulcanForge.InsideKey, skyMode == VulcanSunset.SkyMode ? dimension : -1);
        player.Entity.WatchedAttributes.SetBool(VioletSkyRenderer.VoidSkyKey, isVoid);
        player.Entity.WatchedAttributes.SetInt(VioletSkyRenderer.SkyModeKey, skyMode);
        player.Entity.WatchedAttributes.SetInt(VoidGravity.ZeroStabilityDimension,
            isVoid || destination?.Kind == "rustworld" ? dimension : -1);
        player.Entity.WatchedAttributes.SetInt(VioletSkyRenderer.DimensionKey,
            skyMode != 0 || destination?.Lighting == "violet-dim" ? dimension : -1);
    }

    private void SetClock(IServerPlayer player, long deadline) =>
        clockChannel.SendPacket(new CountdownPacket { DeadlineUnixMs = deadline == long.MaxValue ? 0 : deadline, ServerUnixMs = Now }, player);

    private void Trace(IServerPlayer player, string action, ReturnVisit? visit)
    {
        string record = visit == null ? "missing" :
            $"origin={visit.Dimension}/{visit.X}/{visit.Y}/{visit.Z} requested={visit.Requested?.ToString() ?? "none"} deadline={visit.Deadline} remainingMs={VisitCountdown.Remaining(visit.Deadline, Now)} warnings={visit.Warnings} respawn={visit.RespawnPending}";
        Mod.Logger.Notification("[visit debug] {0}: {1} dim={2} teleporting={3} {4}", player.PlayerName, action,
            player.Entity?.Pos.Dimension, player.Entity?.Teleporting, record);
    }

    private static string At(int dimension, double x, double y, double z) =>
        FormattableString.Invariant($"dim={dimension} x={x:0.###} y={y:0.###} z={z:0.###}");

    private void SaveVisits()
    {
        api.WorldManager.SaveGame.StoreData(SaveKey, JsonSerializer.SerializeToUtf8Bytes(visits));
        api.WorldManager.SaveGame.StoreData(WearKey, JsonSerializer.SerializeToUtf8Bytes(extractionWear));
        api.WorldManager.SaveGame.StoreData(InstanceKey, JsonSerializer.SerializeToUtf8Bytes(instances));
    }

    private DestinationInstance? InstanceFor(int dimension)
    {
        if (dimension == 0 || manifold.Registry.GetByInternalId(dimension) is not { } registered ||
            !registered.Metadata.TryGetValue("retrotale-link", out var marker) ||
            marker is not string encoded || !Guid.TryParseExact(encoded, "N", out var id))
            return null;
        return instances.GetValueOrDefault(id);
    }

    internal bool IsDestination(int dimension) => dimension == township || InstanceFor(dimension) != null;

    internal bool TryCloseLink(IServerPlayer player, Guid id)
    {
        if (!instances.TryGetValue(id, out var instance) || instance.Link.ExpiresAtUnixMs != null) return false;
        string uid = player.PlayerUID;
        var now = Now;
        if (closePrompts.TryGetValue(uid, out var prompt) && prompt.Link == id && prompt.Deadline > now)
        {
            closePrompts.Remove(uid);
            Tell(player, Lang.Get(CloseUntimed(instance) ? "retrotale:notice-link-closed" : "retrotale:notice-link-close-refused"));
        }
        else if (!IsVacant(instance)) Tell(player, Lang.Get("retrotale:notice-link-close-refused"));
        else
        {
            closePrompts[uid] = (id, now + 10000);
            Tell(player, Lang.Get("retrotale:notice-link-confirm",
                Destinations.Get(instance.Link.DestinationId)?.Name ?? instance.Link.DestinationId));
        }
        return true;
    }

    private bool IsVacant(DestinationInstance instance) =>
        !visits.Values.Any(visit => visit.LinkId == instance.Link.Id) &&
        manifold.GetPlayersIn(new AssetLocation(instance.Link.DimensionCode)).Count == 0;

    private bool CloseUntimed(DestinationInstance instance)
    {
        if (instance.Link.ExpiresAtUnixMs != null || !IsVacant(instance) || !instanceRegistry.TryPurge(instance)) return false;
        instances.Remove(instance.Link.Id);
        originLoadRequests.Remove(instance.Link.Id);
        endpointLoadRequests.Remove(instance.Link.Id);
        if (api.World.BlockAccessor.GetBlockEntity(instance.Origin) is FocusEntity focus)
            focus.CloseUntimed(instance.Link.Id);
        SaveVisits();
        return true;
    }

    internal bool IsRegistered(Guid id) => instances.ContainsKey(id);

    private DestinationDefinition? DestinationFor(int dimension) => dimension == township ? Destinations.Township :
        InstanceFor(dimension) is { } instance ? Destinations.Get(instance.Link.DestinationId) : null;

    internal bool IsHauntedDimension(int dimension) => instanceRegistry != null && DestinationFor(dimension)?.Kind == "haunted";

    internal bool IsVoidDimension(int dimension) => instanceRegistry != null && DestinationFor(dimension)?.Kind == "void";

    internal string? ResoluteDestination(int dimension) => instanceRegistry != null &&
        DestinationFor(dimension) is { Kind: "resolute" } destination ? destination.Id : null;

    internal bool IsEvergrowth(int dimension) => ResoluteDestination(dimension) == "evergrowth";

    private void CleanupInstances(long now)
    {
        foreach (var instance in instances.Values.ToArray())
        {
            var link = instance.Link;
            if (link.VisitDeadline > now || visits.Values.Any(visit => visit.LinkId == link.Id)) continue;
            if (!instanceRegistry.TryPurge(instance)) continue;
            instances.Remove(link.Id);
            originLoadRequests.Remove(link.Id);
            endpointLoadRequests.Remove(link.Id);
            if (extractionWear.GetValueOrDefault(link.Id)) extractionWear.Remove(link.Id);
            SaveVisits();
        }
    }

    private void DrawLinks(long now)
    {
        var accessor = api.World.BlockAccessor;
        foreach (var expired in interference.Where(pair => pair.Value.Until <= now).Select(pair => pair.Key).ToArray())
            interference.Remove(expired);
        foreach (var instance in instances.Values)
        {
            var endpoint = instanceRegistry.Endpoint(instance);
            var origin = instance.Origin;
            if (endpoint == null || instance.Link.VisitDeadline <= now) continue;
            if (CanSeeCloche(endpoint) && !EnsureOriginLoaded(instance, now)) continue;
            if (CanSeeCloche(origin) && !EnsureEndpointLoaded(instance, endpoint, now)) continue;
            bool clear = new[] { origin, endpoint }.All(pos =>
                DynamicPlatform.IsComplete(accessor, pos) && DynamicPlatform.HasClearance(accessor, pos));
            if (clear)
            {
                if (instance.Link.IsOpen(now)) DrawCloche(origin, instance.Link.Color, true);
                DrawCloche(endpoint, instance.Link.Color, true);
            }
        }
        if ((now / 140 & 1) == 0)
            foreach (var (pos, flash) in interference)
                DrawCloche(pos, flash.Tint, false);
    }

    private bool EnsureOriginLoaded(DestinationInstance instance, long now)
    {
        var origin = instance.Origin;
        var accessor = api.World.BlockAccessor;
        if (accessor.GetChunkAtBlockPos(origin) != null &&
            accessor.GetChunkAtBlockPos(origin.AddCopy(1, 4, 1)) != null)
        {
            originLoadRequests.Remove(instance.Link.Id);
            return true;
        }
        if (origin.dimension == 0 && originLoadRequests.GetValueOrDefault(instance.Link.Id) <= now)
        {
            originLoadRequests[instance.Link.Id] = now + 5000;
            api.WorldManager.LoadChunkColumnPriority(origin.X >> 5, origin.Z >> 5,
                (origin.X + 1) >> 5, (origin.Z + 1) >> 5, new ChunkLoadOptions());
        }
        return false;
    }

    private bool EnsureEndpointLoaded(DestinationInstance instance, BlockPos endpoint, long now)
    {
        if (api.World.BlockAccessor.GetChunkAtBlockPos(endpoint) != null)
        {
            endpointLoadRequests.Remove(instance.Link.Id);
            return true;
        }
        if (endpointLoadRequests.GetValueOrDefault(instance.Link.Id) <= now)
        {
            endpointLoadRequests[instance.Link.Id] = now + 5000;
            api.WorldManager.LoadChunkColumnForDimension(endpoint.X >> 5, endpoint.Z >> 5, endpoint.dimension);
        }
        return false;
    }

    private bool CanSeeCloche(BlockPos anchor) =>
        api.World.AllOnlinePlayers.Any(player => player.Entity.Pos.Dimension == anchor.dimension &&
            Math.Abs(player.Entity.Pos.X - anchor.X) < 40 && Math.Abs(player.Entity.Pos.Z - anchor.Z) < 40);

    private void DrawCloche(BlockPos anchor, string tint, bool active)
    {
        if (!CanSeeCloche(anchor)) return;
        if (!int.TryParse(tint.TrimStart('#'), System.Globalization.NumberStyles.HexNumber, null, out int rgb))
            rgb = 0xfff5a4;
        int r = rgb >> 16 & 255, g = rgb >> 8 & 255, b = rgb & 255;
        int color = ColorUtil.ToRgba(205, r, g, b);
        // Lift dark destination colors for the light bloom without changing their hue.
        int emission = active ? ColorUtil.ToRgba(255, (r * 3 + 255) / 4, (g * 3 + 255) / 4, (b * 3 + 255) / 4) : 0;
        if (active)
        {
            var nearby = api.World.AllOnlinePlayers.OfType<IServerPlayer>()
                .Where(player => player.Entity.Pos.Dimension == anchor.dimension &&
                    Math.Abs(player.Entity.Pos.X - anchor.X) < 20 && Math.Abs(player.Entity.Pos.Z - anchor.Z) < 20)
                .ToArray();
            if (nearby.Length > 0)
                clockChannel.SendPacket(new ClocheLightPacket
                {
                    X = anchor.X, Y = anchor.Y, Z = anchor.Z, Dimension = anchor.dimension, Tint = rgb
                }, nearby);
        }
        var velocity = new Vec3f();
        for (int i = 0; i < 100; i++)
        {
            double y = api.World.Rand.NextDouble() * 4;
            double angle = api.World.Rand.NextDouble() * Math.Tau;
            double dome = Math.Max(0, y - 2.65) / 1.35;
            double radius = .94 * Math.Sqrt(1 - dome * dome);
            var point = new Vec3d(anchor.X + 1 + Math.Cos(angle) * radius,
                anchor.InternalY + DynamicPlatform.SurfaceHeight + y, anchor.Z + 1 + Math.Sin(angle) * radius);
            api.World.SpawnParticles(new SimpleParticleProperties(1, 0, color, point, point,
                velocity, velocity, .4f, 0, .1f, .14f, EnumParticleModel.Quad)
            {
                LightEmission = emission
            });
        }
    }

    internal bool ShouldChargeWear(Guid link, long now) =>
        !extractionWear.GetValueOrDefault(link) &&
        (extractionWear.ContainsKey(link) || visits.Values.Any(v => v.RequiresWear(link, now)));

    internal void AcknowledgeWear(Guid link)
    {
        if (visits.Values.Any(v => v.LinkId == link)) extractionWear[link] = true;
        else extractionWear.Remove(link);
        SaveVisits();
    }

    private void DriveReturn(IServerPlayer player, ReturnVisit visit)
    {
        string uid = player.PlayerUID;
        var entity = player.Entity;
        var pos = entity.Pos;
        if (visit.ConfirmsArrival(pos.Dimension, pos.X, pos.Y, pos.Z, entity.Teleporting))
        {
            Trace(player, $"actual arrival [{At(pos.Dimension, pos.X, pos.Y, pos.Z)}] confirmed; clearing record", visit);
            visits.Remove(uid);
            if (visit.LinkId is { } link && extractionWear.GetValueOrDefault(link) &&
                !visits.Values.Any(v => v.LinkId == link)) extractionWear.Remove(link);
            retryReturnAt.Remove(uid);
            loadingReturn.Remove(uid);
            lastClock.Remove(uid);
            SaveVisits();
            StandUp(player);
            SetClock(player, 0);
            return;
        }

        long now = api.World.ElapsedMilliseconds;
        if (entity.Teleporting || loadingReturn.GetValueOrDefault(uid).Deadline > now ||
            retryReturnAt.GetValueOrDefault(uid) > now) return;
        loadingReturn.Remove(uid);
        retryReturnAt[uid] = now + 5000;
        if (visit.Requested is { } requested)
            Trace(player, $"requested [{At(requested.Dimension, requested.CenterX, requested.Y, requested.CenterZ)}], actual [{At(pos.Dimension, pos.X, pos.Y, pos.Z)}]; retrying saved anchor", visit);

        var target = manifold.Registry.Get(Overworld);
        var acc = api.World.BlockAccessor;
        var anchor = new BlockPos(visit.X, visit.Y, visit.Z, visit.Dimension);
        if (target == null || target.InternalId != 0 || visit.Dimension != target.InternalId || !acc.IsValidPos(anchor))
        {
            Trace(player, "invalid saved overworld anchor; record retained", visit);
            return;
        }

        const int radius = ReturnVisit.LandingRadius;
        var ticket = new object();
        loadingReturn[uid] = (ticket, now + 30_000);
        api.WorldManager.LoadChunkColumnPriority(
            Math.Max(0, anchor.X - radius) >> 5, Math.Max(0, anchor.Z - radius) >> 5,
            Math.Min(acc.MapSizeX - 1, anchor.X + radius) >> 5, Math.Min(acc.MapSizeZ - 1, anchor.Z + radius) >> 5,
            new ChunkLoadOptions
            {
                OnLoaded = () => api.Event.EnqueueMainThreadTask(() =>
                {
                    if (loadingReturn.GetValueOrDefault(uid).Ticket != ticket) return;
                    loadingReturn.Remove(uid);
                    if (player.ConnectionState != EnumClientState.Playing || api.World.PlayerByUid(uid) != player ||
                        player.Entity is not { Alive: true, Teleporting: false } live ||
                        visits.GetValueOrDefault(uid) != visit) return;
                    var landing = FindLanding(acc, visit);
                    if (landing == null)
                    {
                        Trace(player, "no safe landing beside saved DT; retaining record for retry", visit);
                        return;
                    }
                    var pending = visit with { Requested = landing };
                    visits[uid] = pending;
                    SaveVisits();
                    Trace(player, $"request [{At(landing.Dimension, landing.CenterX, landing.Y, landing.CenterZ)}] from [{At(live.Pos.Dimension, live.Pos.X, live.Pos.Y, live.Pos.Z)}]", pending);
                    if (live.Pos.Dimension == landing.Dimension)
                        live.TeleportToDouble(landing.CenterX, landing.Y + (double)landing.Dimension * BlockPos.DimensionBoundary, landing.CenterZ);
                    else if (!manifold.Transitions.TryTeleportPlayer(player, Overworld,
                        new TransitionOptions { OverridePosition = new BlockPos(landing.X, landing.Y, landing.Z, landing.Dimension) }))
                        Trace(player, "Manifold rejected requested landing; retaining record for retry", pending);
                }, "retrotale-return")
            });
    }

    private static ReturnLanding? FindLanding(IBlockAccessor acc, ReturnVisit visit)
    {
        // Nearest horizontal ring first, then nearest height. The original block need not exist.
        int height = ReturnVisit.LandingRadius;
        for (int radius = 1; radius <= ReturnVisit.LandingRadius; radius++)
        for (int step = 0; step <= 2 * height; step++)
        {
            int dy = step % 2 == 0 ? step / 2 : -(step + 1) / 2;
            for (int dx = -radius; dx <= radius; dx++)
            for (int dz = -radius; dz <= radius; dz++)
            {
                if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != radius) continue;
                var floor = new BlockPos(visit.X + dx, visit.Y + dy, visit.Z + dz, visit.Dimension);
                var feet = floor.UpCopy();
                var head = feet.UpCopy();
                if (visit.OnPlatform(feet.X, feet.Z)) continue;
                if (floor.Y < 0 || head.Y >= acc.MapSizeY ||
                    !acc.IsValidPos(floor) || !acc.IsValidPos(head) ||
                    acc.GetChunkAtBlockPos(floor) == null || acc.GetChunkAtBlockPos(feet) == null ||
                    acc.GetChunkAtBlockPos(head) == null ||
                    !acc.GetBlock(floor, BlockLayersAccess.Solid).SideSolid[BlockFacing.UP.Index] ||
                    acc.GetBlock(floor, BlockLayersAccess.Fluid).Id != 0 ||
                    acc.GetBlock(feet, BlockLayersAccess.Solid).Id != 0 ||
                    acc.GetBlock(head, BlockLayersAccess.Solid).Id != 0 ||
                    acc.GetBlock(feet, BlockLayersAccess.Fluid).Id != 0 ||
                    acc.GetBlock(head, BlockLayersAccess.Fluid).Id != 0) continue;
                return new ReturnLanding(feet.X, feet.Y, feet.Z, feet.dimension);
            }
        }
        return null;
    }

    private void Tick(float dt)
    {
        long now = Now, elapsed = api.World.ElapsedMilliseconds;
        if (elapsed >= nextCleanup)
        {
            nextCleanup = elapsed + 2000;
            CleanupInstances(now);
        }
        if (elapsed >= nextGlow)
        {
            nextGlow = elapsed + 240;
            DrawLinks(now);
        }
        foreach (var player in api.World.AllOnlinePlayers.OfType<IServerPlayer>())
        {
            if (player.ConnectionState != EnumClientState.Playing || player.Entity is not { Alive: true } entity) continue;
            string uid = player.PlayerUID;
            if (!trackers.TryGetValue(uid, out var tracker)) trackers[uid] = tracker = new();
            var pos = entity.Pos;
            bool inside = IsDestination(pos.Dimension);

            if (visits.TryGetValue(uid, out var visit))
            {
                if (visit.Due(now) is { } reason)
                {
                    if (visit.PendingReason == null) BeginReturn(player, visit, reason);
                    if (!CarriedByHand(player, reason)) DriveReturn(player, visits[uid]);
                    tracker.Reset();
                    continue;
                }
                if (visit.InstabilityAt != null && ResoluteDestination(pos.Dimension) != null)
                {
                    if (!entity.WatchedAttributes.GetBool(InstabilityKey))
                        entity.WatchedAttributes.SetBool(InstabilityKey, true);
                    tracker.Reset();
                    continue;
                }
                // A teleport can be committed before the engine updates Pos or Teleporting.
                // Do not infer departure or erase a persisted visit from position polling.
                var (sync, trace) = lastClock.GetValueOrDefault(uid);
                if (trace == 0 || elapsed >= trace)
                {
                    Trace(player, "heartbeat", visit);
                    trace = elapsed + 30_000;
                }
                if (inside)
                {
                    long remaining = visit.Deadline == long.MaxValue ? 0 : VisitCountdown.Remaining(visit.Deadline, now);
                    if (sync == 0 || elapsed >= sync)
                    {
                        SetClock(player, visit.Deadline);
                        sync = elapsed + 5000;
                    }
                    var (mask, notice) = VisitCountdown.Warnings(remaining, visit.Warnings, Destinations.WarningSeconds);
                    if (notice != 0)
                    {
                        visits[uid] = visit = visit with { Warnings = mask };
                        Trace(player, $"warning threshold {notice}s", visit);
                        Tell(player, Lang.Get("retrotale:notice-remaining", VisitCountdown.Display(remaining),
                            DestinationFor(pos.Dimension)?.Name ?? Destinations.Township.Name));
                    }
                }
                lastClock[uid] = (sync, trace);
            }
            // Travel is triggered by sitting (not sneaking). After any transfer the player
            // must stand up once before sitting can trigger again, so nobody bounces back.
            bool sitting = entity.Controls.FloorSitting;
            if (!sitting) mustStand.Remove(uid);
            if (entity.Teleporting || !sitting || mustStand.Contains(uid))
            {
                tracker.Reset();
                continue;
            }
            var feet = new BlockPos((int)Math.Floor(pos.X), (int)Math.Floor(pos.Y - .05), (int)Math.Floor(pos.Z), pos.Dimension);
            var block = api.World.BlockAccessor.GetBlock(feet);
            string key = $"{feet.dimension}/{feet.X}/{feet.Y}/{feet.Z}";
            if (inside)
            {
                if (InstanceFor(pos.Dimension) is { } linked)
                {
                    var endpoint = instanceRegistry.Endpoint(linked);
                    if (endpoint == null || block is not DynamicPlatform part || !part.Anchor(feet).Equals(endpoint) ||
                        !entity.OnGround || !DynamicPlatform.OnSurface(feet.Y, pos.Y))
                    {
                        tracker.Reset();
                        continue;
                    }
                    if (!EnsureOriginLoaded(linked, now)) { tracker.Reset(); continue; }
                    if (linked.Link.VisitDeadline <= now || !tracker.Update(linked.Link.Id, linked.Link.DimensionCode, true, elapsed))
                        continue;
                    // A destroyed overworld deck cannot interfere with evacuation.
                    // Still enforce clearance at the endpoint and at intact origins.
                    if (DynamicPlatform.IsComplete(api.World.BlockAccessor, linked.Origin)
                        ? !CheckClearance(player, linked.Origin, linked.Link.Color, endpoint)
                        : !DynamicPlatform.HasClearance(api.World.BlockAccessor, endpoint))
                    {
                        tracker.Reset();
                        continue;
                    }
                    visit ??= new ReturnVisit(linked.X, linked.Y, linked.Z, linked.OriginDimension,
                        linked.Link.VisitDeadline, LinkId: linked.Link.Id);
                    BeginReturn(player, visit, ReturnReason.Pad);
                    continue;
                }
                var pad = feet;
                if (block.Code != PadCode)
                    pad = new BlockPos(feet.X, (int)Math.Ceiling(pos.Y - SneakTracker.ReturnPadVerticalTolerance) - 1, feet.Z, pos.Dimension);
                if (api.World.BlockAccessor.GetBlock(pad).Code == PadCode)
                {
                    string padKey = $"{pad.dimension}/{pad.X}/{pad.Y}/{pad.Z}";
                    if (tracker.UpdateReturnPad(ReturnSession, padKey, true, entity.OnGround,
                        pos.Y - (pad.Y + 1), elapsed))
                    {
                        if (visit != null) BeginReturn(player, visit, ReturnReason.Pad);
                        else Trace(player, "return refused: original DT record unavailable", null);
                    }
                }
                else tracker.Reset();
                continue;
            }
            FocusEntity? focus = block is DynamicPlatform dynamicPart
                ? dynamicPart.GetFocus(api.World.BlockAccessor, feet)
                : block.Code == PlatformCode ? api.World.BlockAccessor.GetBlockEntity(feet) as FocusEntity : null;
            if (!entity.OnGround || pos.Dimension != 0 || focus == null ||
                (focus.IsDynamic && (!DynamicPlatform.OnSurface(feet.Y, pos.Y) ||
                    !DynamicPlatform.IsComplete(api.World.BlockAccessor, focus.Pos))))
            {
                tracker.Reset();
                continue;
            }
            key = $"{focus.Pos.dimension}/{focus.Pos.X}/{focus.Pos.Y}/{focus.Pos.Z}";
            focus.Expire(now);
            if (focus.Deadline == 0 && !focus.Matched && !focus.ForgeReady) { tracker.Reset(); continue; }
            if (focus.IsDynamic && StormBlocksTransplanar())
            {
                tracker.Reset();
                if (mustStand.Add(uid)) Tell(player, Lang.Get("retrotale:notice-storm-lockout"));
                continue;
            }
            if (focus.ForgeReady)
            {
                if (tracker.Update(focus.Session, key, true, elapsed) &&
                    CheckClearance(player, focus.Pos, Destinations.Get(VulcanForge.DestinationId)?.Color ?? "#e0562b"))
                    Vulcan?.EnterThrough(player, focus);
                continue;
            }
            if (focus.LinkId is Guid link && instances.GetValueOrDefault(link) is { } active &&
                instanceRegistry.Endpoint(active) is { } deck && !EnsureEndpointLoaded(active, deck, now))
            {
                tracker.Reset();
                continue;
            }
            if (focus.Deadline == 0 && focus.Destination is { Implemented: false })
            {
                if (tracker.Update(focus.Session, key, true, elapsed))
                    Tell(player, Lang.Get(focus.Destination.Id == VulcanForge.DestinationId ? "retrotale:vulcan-dt-relics" : "retrotale:notice-unreachable"));
                continue;
            }
            if (tracker.Update(focus.Session, key, true, elapsed)) Enter(player, feet, focus);
        }
    }

    private void PrepareTownship()
    {
        if (!generated)
        {
            manifold.GenerateRegion(TownshipCode, new BlockPos(Township.X, Township.Floor + 1, Township.Z, township));
            manifold.RelightRegion(TownshipCode,
                new BlockPos(Township.X - 14, Township.Floor - 3, Township.Z - 12, township),
                new BlockPos(Township.X + 15, Township.Floor + 5, Township.Z + 14, township));
            generated = true;
            Mod.Logger.Notification("Forgotten Township ready.");
        }
    }

    private void Enter(IServerPlayer player, BlockPos pos, FocusEntity focus, ItemSlot? gear = null)
    {
        if (focus.IsDynamic && StormBlocksTransplanar())
        {
            Tell(player, Lang.Get("retrotale:notice-storm-lockout"));
            return;
        }

        bool opening = focus.Deadline == 0;
        long now = Now;
        DestinationInstance? instance = null;
        if (opening)
        {
            if (focus.Destination is not { Implemented: true } destination) return;
            if (focus.IsDynamic && gear == null && !CheckClearance(player, focus.Pos, destination.Color)) return;
            instance = DestinationInstance.Create(destination, focus.Pos, now);
            instances.Add(instance.Link.Id, instance);
            try
            {
                instanceRegistry.Register(instance);
                instanceRegistry.Prepare(instance);
            }
            catch (Exception error)
            {
                DiscardUnopened(instance);
                Mod.Logger.Error("Could not prepare destination {0}: {1}", instance.Link.DimensionCode, error);
                Tell(player, Lang.Get("retrotale:notice-link-failed"));
                return;
            }
            Mod.Logger.Notification("Opened destination {0} with seed {1}.", instance.Link.DimensionCode, instance.Link.Seed);
        }
        else if (focus.LinkId is Guid existing)
            instance = instances.GetValueOrDefault(existing);
        if (!opening && instance != null && !instance.Link.IsOpen(now)) return;
        if (!opening && instance == null && focus.ActiveLink is { DimensionCode: not "retrotale:township" })
        {
            Tell(player, Lang.Get("retrotale:notice-link-failed"));
            return;
        }
        if (instance != null && focus.IsDynamic &&
            (gear == null ? !CheckClearance(player, focus.Pos, instance.Link.Color, instanceRegistry.Endpoint(instance)) :
                !ClearInterference(player, gear, focus.Pos, instanceRegistry.Endpoint(instance))))
        {
            if (opening) DiscardUnopened(instance);
            return;
        }
        if (instance == null) PrepareTownship();
        long deadline = opening ? instance!.Link.ExpiresAtUnixMs ?? long.MaxValue : focus.Deadline;
        if (deadline <= now) { focus.Expire(now); return; }

        var uid = player.PlayerUID;
        var original = focus.Pos;
        var visit = new ReturnVisit(original.X, original.Y, original.Z, original.dimension,
            instance?.Link.VisitDeadline ?? deadline);
        Trace(player, $"original DT [{At(original.dimension, original.X, original.Y, original.Z)}] sampled feet [{At(pos.dimension, pos.X, pos.Y, pos.Z)}]", visit);
        var consumed = opening ? focus.Open(instance!.Link) : null;
        var previous = visits.GetValueOrDefault(uid);
        if (opening && consumed == null)
        {
            DiscardUnopened(instance!);
            return;
        }
        visit = visit with { LinkId = instance?.Link.Id ?? focus.LinkId };
        visits[uid] = visit;
        lastClock.Remove(uid);
        Trace(player, opening ? "opening shared link" : "re-entry using existing shared link", visit);
        if (gear != null)
        {
            // Force changes the link but does not override sitting or teleport a killed entity.
            if (previous == null) visits.Remove(uid); else visits[uid] = previous;
            focus.MarkDirty();
            SaveVisits();
            return;
        }
        bool moved = false;
        var destinationCode = instance == null ? TownshipCode : new AssetLocation(instance.Link.DimensionCode);
        try
        {
            // Manifold offsets a block-position override by half a block horizontally.
            // Start above the deck so gravity settles the player on its collision surface.
            var deck = instance == null ? null : instanceRegistry.Endpoint(instance);
            var options = deck == null ? default : new TransitionOptions { OverridePosition = deck.UpCopy() };
            moved = manifold.Transitions.TryTeleportPlayer(player, destinationCode, options);
        }
        finally
        {
            if (!moved)
            {
                if (previous == null) visits.Remove(uid); else visits[uid] = previous;
                Trace(player, "entry rejected; restored previous state", previous);
                if (consumed != null) focus.Cancel(consumed);
                if (opening) DiscardUnopened(instance!);
            }
        }
        if (!moved) return;
        if (opening) focus.MarkDirty();
        SaveVisits();

    }

    private void DiscardUnopened(DestinationInstance instance)
    {
        if (instanceRegistry.TryPurge(instance)) instances.Remove(instance.Link.Id);
        else instances[instance.Link.Id] = instance with { Link = instance.Link with { ExpiresAtUnixMs = Now } };
        SaveVisits();
    }

    private bool CheckClearance(IServerPlayer player, BlockPos origin, string tint, BlockPos? endpoint = null)
    {
        var accessor = api.World.BlockAccessor;
        if (!DynamicPlatform.IsComplete(accessor, origin) || !DynamicPlatform.HasClearance(accessor, origin))
        {
            interference[origin.Copy()] = (Now + 8000, tint);
            if (endpoint != null) interference[endpoint.Copy()] = (Now + 8000, tint);
            Tell(player, Lang.Get("retrotale:notice-interference-origin"));
            return false;
        }
        if (endpoint != null && (!DynamicPlatform.IsComplete(accessor, endpoint) || !DynamicPlatform.HasClearance(accessor, endpoint)))
        {
            interference[origin.Copy()] = (Now + 8000, tint);
            interference[endpoint.Copy()] = (Now + 8000, tint);
            Tell(player, Lang.Get("retrotale:notice-interference-destination"));
            return false;
        }
        return true;
    }

    internal bool TryLinkGear(IServerPlayer player, BlockPos anchor, ItemSlot slot)
    {
        string? gear = slot.Itemstack?.Collectible.Code.ToString();
        if (gear is not ("game:gear-rusty" or "game:gear-temporal")) return false;
        long now = Now;
        var instance = InstanceFor(anchor.dimension);
        if (instance != null && instanceRegistry.Endpoint(instance)?.Equals(anchor) != true) return false;
        if (instance == null && api.World.BlockAccessor.GetBlockEntity(anchor) is FocusEntity local &&
            local.LinkId is Guid id)
            instance = instances.GetValueOrDefault(id);
        if (instance == null || instance.Link.VisitDeadline <= now) return false;
        if (gear == "game:gear-temporal" && StormBlocksTransplanar())
        {
            Tell(player, Lang.Get("retrotale:notice-storm-lockout"));
            return true;
        }

        var link = instance.Link;
        LinkState updated;
        bool closing = gear == "game:gear-rusty";
        if (closing)
        {
            if (slot.StackSize < 4)
            {
                Tell(player, Lang.Get("retrotale:notice-rusty-gear-stack"));
                return true;
            }
            updated = link with { ExpiresAtUnixMs = now, DestinationExpiresAtUnixMs = now };
        }
        else
        {
            if (!link.IsOpen(now)) return false;
            var upgrade = link.AddTemporalGear(now, Destinations.Get(link.DestinationId)?.VisitMinutes);
            if (upgrade == null)
            {
                Tell(player, Lang.Get("retrotale:notice-link-gear-refused"));
                return true;
            }
            updated = upgrade;
        }

        if (!EnsureOriginLoaded(instance, now))
        {
            Tell(player, Lang.Get("retrotale:notice-link-origin-loading"));
            return true;
        }
        instances[link.Id] = instance with { Link = updated };
        if (api.World.BlockAccessor.GetBlockEntity(instance.Origin) is FocusEntity focus)
            focus.UpdateLink(updated);
        foreach (var (uid, visit) in visits.ToArray())
        {
            if (visit.LinkId != link.Id || visit.Due(now) != null) continue;
            visits[uid] = closing
                ? visit.Begin(ReturnReason.ForcedClose)
                : visit with { Deadline = updated.VisitDeadline, Warnings = 0 };
            lastClock.Remove(uid);
        }
        SaveVisits();
        if (!closing)
        {
            slot.TakeOut(1);
            slot.MarkDirty();
        }
        Tell(player, Lang.Get(closing ? "retrotale:notice-link-closed" :
            updated.ExpiresAtUnixMs == null ? "retrotale:notice-link-gear-permanent" : "retrotale:notice-link-gear-extended"));
        return true;
    }

    internal bool TryForce(IServerPlayer player, BlockPos anchor, ItemSlot slot)
    {
        if (slot.Empty || slot.Itemstack.Collectible.Code.ToString() != "game:gear-temporal") return false;
        if (RestrictsTemporalGears(anchor.dimension))
        {
            api.ModLoader.GetModSystem<ResoluteGuardians>().ProvokeWithGear(player);
            return true;
        }
        var instance = InstanceFor(anchor.dimension);
        if (instance != null && instanceRegistry.Endpoint(instance)?.Equals(anchor) != true) return false;
        var origin = instance?.Origin ?? anchor;
        if (interference.GetValueOrDefault(origin).Until <= Now) return false;
        if (StormBlocksTransplanar())
        {
            Tell(player, Lang.Get("retrotale:notice-storm-lockout"));
            return true;
        }
        if (instance != null)
        {
            if (instance.Link.IsOpen(Now) && EnsureOriginLoaded(instance, Now)) ClearInterference(player, slot, origin, anchor);
            return true;
        }
        if (api.World.BlockAccessor.GetBlockEntity(origin) is not FocusEntity focus ||
            (focus.Deadline == 0 && focus.Destination is not { Implemented: true })) return false;
        if (focus.LinkId is Guid id && instances.TryGetValue(id, out var existing))
            ClearInterference(player, slot, origin, instanceRegistry.Endpoint(existing));
        else if (focus.Deadline == 0) Enter(player, origin, focus, slot);
        return true;
    }

    internal bool StormBlocksTransplanar() =>
        temporalStability?.StormData?.nowStormActive == true || resoluteStormActive?.Invoke() == true;

    private bool ClearInterference(IServerPlayer player, ItemSlot slot, BlockPos origin, BlockPos? endpoint)
    {
        var accessor = api.World.BlockAccessor;
        if (endpoint == null || !DynamicPlatform.IsComplete(accessor, origin) ||
            !DynamicPlatform.IsComplete(accessor, endpoint)) return false;
        BlockPos[] blocked = new[] { origin, endpoint }.Where(pos => !DynamicPlatform.HasClearance(accessor, pos)).ToArray();
        var volume = blocked.SelectMany(DynamicPlatform.Clearance).ToArray();
        if (volume.Length == 0 || volume.Any(pos => !accessor.IsValidPos(pos) ||
            ((accessor.GetBlock(pos, BlockLayersAccess.Solid).Id != 0 ||
              accessor.GetBlock(pos, BlockLayersAccess.Fluid).Id != 0) &&
             !api.World.Claims.TryAccess(player, pos, EnumBlockAccessFlags.BuildOrBreak)))) return false;
        slot.TakeOut(1);
        slot.MarkDirty();
        foreach (var pos in volume)
        {
            if (accessor.GetBlock(pos, BlockLayersAccess.Solid).Id != 0) accessor.SetBlock(0, pos, BlockLayersAccess.Solid);
            if (accessor.GetBlock(pos, BlockLayersAccess.Fluid).Id != 0) accessor.SetBlock(0, pos, BlockLayersAccess.Fluid);
        }
        foreach (var deck in blocked)
        {
            var center = new Vec3d(deck.X + 1, deck.InternalY + 3, deck.Z + 1);
            foreach (var entity in api.World.GetEntitiesAround(center, 6, 8, e => e.Pos.Dimension == deck.dimension))
            {
                var box = entity.CollisionBox;
                var p = entity.Pos;
                if (p.X + box.X2 > deck.X && p.X + box.X1 < deck.X + 2 &&
                    p.Y + box.Y2 > deck.Y + 1 && p.Y + box.Y1 < deck.Y + 5 &&
                    p.Z + box.Z2 > deck.Z && p.Z + box.Z1 < deck.Z + 2)
                    entity.Die(EnumDespawnReason.Death, new DamageSource { Source = EnumDamageSource.Internal, Type = EnumDamageType.Injury });
            }
            interference.Remove(deck);
        }
        interference.Remove(origin);
        return true;
    }

    private void OnInstabilityPlaced(IServerPlayer player, int oldBlockId, BlockSelection selection, ItemStack stack)
    {
        if (selection?.Position is not { } pos || player.Entity.Pos.Dimension != pos.dimension ||
            ResoluteDestination(pos.dimension) == null ||
            stack?.Collectible.Code is not { Domain: "temporalfield" } code ||
            code.Path is not ("woodidol" or "metalidol" or "metalblock-dormant" or "metalblock-lit"))
            return;

        long deadline = Now + 3500;
        var link = InstanceFor(pos.dimension);
        if (link == null) return;
        foreach (var occupant in api.World.AllOnlinePlayers.OfType<IServerPlayer>())
        {
            if (occupant.Entity is not { Alive: true } entity || entity.Pos.Dimension != pos.dimension) continue;
            string uid = occupant.PlayerUID;
            var visit = visits.GetValueOrDefault(uid) ?? new ReturnVisit(link.X, link.Y, link.Z,
                link.OriginDimension, link.Link.ExpiresAtUnixMs ?? long.MaxValue, LinkId: link.Link.Id);
            if (visit.PendingReason != null || visit.InstabilityAt != null) continue;
            visits[uid] = visit with { InstabilityAt = deadline };
            entity.WatchedAttributes.SetBool(InstabilityKey, true);
            Tell(occupant, "The Temporal Field tears at this place. You are being forced out.");
        }
        SaveVisits();
    }

    internal bool TryAvaloyReturn(IServerPlayer player) => TryReturnThroughLink(player, ReturnReason.Avaloy);

    internal bool TryReturnThroughSanzu(IServerPlayer player) =>
        RestrictsTemporalGears(player.Entity.Pos.Dimension) && TryReturnThroughLink(player, ReturnReason.Sanzu);

    private bool TryReturnThroughLink(IServerPlayer player, ReturnReason reason)
    {
        int dimension = player.Entity.Pos.Dimension;
        if (player.Entity is not { Alive: true, Teleporting: false } || !IsDestination(dimension)) return false;
        var link = InstanceFor(dimension);
        var visit = visits.GetValueOrDefault(player.PlayerUID);
        if (visit == null && link != null)
            visit = new ReturnVisit(link.X, link.Y, link.Z, link.OriginDimension,
                link.Link.VisitDeadline, LinkId: link.Link.Id);
        if (visit == null) return false;
        if (visit.PendingReason != null || visit.InstabilityAt != null || visit.Due(Now) != null) return false;
        BeginReturn(player, visit, reason);
        return true;
    }

    internal bool RestrictsTemporalGears(int dimension) =>
        DestinationFor(dimension)?.Kind is "resolute" or "rustworld";

    private void BeginReturn(IServerPlayer player, ReturnVisit visit, ReturnReason reason)
    {
        var pending = visit.Begin(reason);
        visits[player.PlayerUID] = pending;
        if (reason == ReturnReason.Expiry && pending.LinkId is { } link) extractionWear.TryAdd(link, false);
        SaveVisits();
        var worldSpawn = api.World.DefaultSpawnPosition;
        var origin = manifold.Transitions.GetOrigin(player);
        string manifoldOrigin = origin == null ? "missing" : At(origin.Dimension.InternalId, origin.X, origin.Y, origin.Z);
        Trace(player, $"{reason} return started; Manifold origin [{manifoldOrigin}] diagnostic only; default spawn [{At(worldSpawn.Dimension, worldSpawn.X, worldSpawn.Y, worldSpawn.Z)}] not used", pending);
        if (reason == ReturnReason.Expiry && IsDestination(player.Entity.Pos.Dimension))
        {
            var p = player.Entity.Pos;
            // Particles and sound only. The engine lightning strike also applies damage and fire.
            for (int i = 0; i < 12; i++)
            {
                var a = new Vec3d(p.X + Math.Sin(i * 2.1) * .23, p.InternalY + i * .3, p.Z);
                api.World.SpawnParticles(8, ColorUtil.ToRgba(255, 205, 225, 255), a, a.Clone().Add(.13, .27, .13),
                    new Vec3f(), new Vec3f(), .35f, 0, .18f);
            }
        }
    }

    private static void Tell(IServerPlayer player, string text) => player.SendMessage(GlobalConstants.GeneralChatGroup, text, EnumChatType.Notification);
}
