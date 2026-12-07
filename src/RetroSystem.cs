using Manifold.Api.Events;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using System.Text.Json;
using Manifold.Api.Server;
using Manifold.Api.Transitions;
using RetroTale.Core;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace RetroTale;

public sealed class RetroSystem : ModSystem
{
    private static readonly AssetLocation TownshipCode = new("retrotale", "township");
    private static readonly AssetLocation PlatformCode = new("retrotale", "transplanar");
    private static readonly AssetLocation PadCode = new("retrotale", "returnpad");
    private static readonly AssetLocation Overworld = new("manifold", "overworld");
    private const string Channel = "retrotale-countdown";
    private IServerNetworkChannel clockChannel = null!;
    private CountdownHud? hud;
    private ClientAtlasWorkaround? atlasWorkaround;
    private readonly Dictionary<string, (long Sync, long Trace)> lastClock = new();
    private readonly Dictionary<string, object> loadingReturn = new();
    private readonly Dictionary<string, long> retryReturnAt = new();
    private const string SaveKey = "retrotale-visits-v1";
    private const string WearKey = "retrotale-wear-v2";
    private Dictionary<Guid, bool> extractionWear = new();
    private static readonly Guid ReturnSession = new("853c2610-3db7-434b-b4d5-cb04458b6782");
    private ICoreServerAPI api = null!;
    private IManifoldServer manifold = null!;
    private int township;
    private TownshipDeath? death;
    private bool generated;
    private Dictionary<string, ReturnVisit> visits = new();
    private readonly Dictionary<string, SneakTracker> trackers = new();
    private readonly HashSet<string> mustStand = new();
    internal const string StandUpKey = "retrotale-standup";
    internal static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    public override double ExecuteOrder() => 1.1;
    public override void Start(ICoreAPI core)
    {
        // The Normal phase (StartClientSide) follows texture atlas startup.
        if (core.Side == EnumAppSide.Client) ConfigureClientAtlas();
        core.RegisterBlockClass("RetroTalePlatform", typeof(Platform));
        core.RegisterBlockClass("RetroTaleDynamicPlatform", typeof(DynamicPlatform));
        core.RegisterItemClass("RetroTaleDirective", typeof(Directive));
        core.RegisterBlockEntityClass("RetroTaleFocus", typeof(FocusEntity));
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
        var channel = capi.Network.RegisterChannel(Channel).RegisterMessageType<CountdownPacket>();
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
        clockChannel = sapi.Network.RegisterChannel(Channel).RegisterMessageType<CountdownPacket>();
        manifold = sapi.GetManifoldServer(this) ?? throw new InvalidOperationException("RetroTale requires Manifold 0.6.1.");
        var worldgen = new Township();
        manifold.Registry.ColumnGenerated += worldgen.StockChest;
        township = manifold.Registry.Define(TownshipCode).WithWorldgen(worldgen)
            .WithFixedSpawn(new BlockPos(Township.X, Township.Floor + 1, Township.Z, 0))
            .WithGenerationRadius(1).WithRespawnBehavior(RespawnBehavior.Overworld).RegisterStatic().InternalId;
        death = new TownshipDeath(township);
        manifold.Transitions.PlayerEntered += OnEnteredDimension;
        api.Event.PlayerDeath += (player, _) =>
        {
            if (player.Entity.Pos.Dimension != township) return;
            if (visits.TryGetValue(player.PlayerUID, out var record))
                BeginReturn(player, record, ReturnReason.Death);
            else
                Trace(player, "death with no saved DT anchor", null);
        };
        api.Event.PlayerNowPlaying += player =>
        {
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
            Mod.Logger.Notification("[visit debug] Loaded {0} visitor records", visits.Count);
        };
        api.Event.GameWorldSave += SaveVisits;
        api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, PrepareTownship);
        api.Event.PlayerLeave += player =>
        {
            string uid = player.PlayerUID;
            trackers.Remove(uid);
            lastClock.Remove(uid);
            loadingReturn.Remove(uid);
            retryReturnAt.Remove(uid);
            if (visits.TryGetValue(uid, out var disconnected)) Trace(player, "disconnect; record retained", disconnected);
        };
        api.Event.RegisterGameTickListener(Tick, 50);
    }

    public override void Dispose()
    {
        if (manifold != null) manifold.Transitions.PlayerEntered -= OnEnteredDimension;
        death?.Dispose();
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
        StandUp(player);
        if (e.TargetDimension.InternalId == township)
        {
            if (visits.TryGetValue(uid, out var arrival))
            {
                Trace(player, "arrival committed", arrival);
                SetClock(player, arrival.Deadline);
                Tell(player, $"RetroTale: Forgotten Township. Time remaining {VisitCountdown.Display(VisitCountdown.Remaining(arrival.Deadline, Now))}. If you die here you keep your items (except falling into the Void).");
            }
            return;
        }
        if (e.SourceDimension.InternalId != township) return;
        SetClock(player, 0);
        lastClock.Remove(uid);
        if (!visits.TryGetValue(uid, out var visit)) return;
        visits[uid] = visit.Begin(e.IsRespawn ? ReturnReason.Death : ReturnReason.Pad);
        SaveVisits();
        Trace(player, $"Manifold departure event respawn={e.IsRespawn} target={e.TargetDimension.InternalId}/{e.TargetPosition.X}/{e.TargetPosition.Y}/{e.TargetPosition.Z}; awaiting actual arrival", visits[uid]);
    }
    private void SetClock(IServerPlayer player, long deadline) =>
        clockChannel.SendPacket(new CountdownPacket { DeadlineUnixMs = deadline, ServerUnixMs = Now }, player);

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
            lastClock.Remove(uid);
            SaveVisits();
            SetClock(player, 0);
            return;
        }

        long now = api.World.ElapsedMilliseconds;
        if (entity.Teleporting || loadingReturn.ContainsKey(uid) || retryReturnAt.GetValueOrDefault(uid) > now) return;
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
        loadingReturn[uid] = ticket;
        api.WorldManager.LoadChunkColumnPriority(
            Math.Max(0, anchor.X - radius) >> 5, Math.Max(0, anchor.Z - radius) >> 5,
            Math.Min(acc.MapSizeX - 1, anchor.X + radius) >> 5, Math.Min(acc.MapSizeZ - 1, anchor.Z + radius) >> 5,
            new ChunkLoadOptions
            {
                OnLoaded = () => api.Event.EnqueueMainThreadTask(() =>
                {
                    if (loadingReturn.GetValueOrDefault(uid) != ticket) return;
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
                    {
                        live.TeleportToDouble(landing.CenterX, landing.Y, landing.CenterZ);
                        StandUp(player);
                    }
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
                if (!acc.IsValidPos(floor) || !acc.IsValidPos(head) ||
                    !acc.GetBlock(floor, BlockLayersAccess.Solid).SideSolid[BlockFacing.UP.Index] ||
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
        foreach (var player in api.World.AllOnlinePlayers.OfType<IServerPlayer>())
        {
            if (player.ConnectionState != EnumClientState.Playing || player.Entity is not { Alive: true } entity) continue;
            string uid = player.PlayerUID;
            if (!trackers.TryGetValue(uid, out var tracker)) trackers[uid] = tracker = new();
            var pos = entity.Pos;
            bool inside = pos.Dimension == township;

            if (visits.TryGetValue(uid, out var visit))
            {
                if (visit.Due(now) is { } reason)
                {
                    if (visit.PendingReason == null) BeginReturn(player, visit, reason);
                    DriveReturn(player, visits[uid]);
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
                    long remaining = VisitCountdown.Remaining(visit.Deadline, now);
                    if (sync == 0 || elapsed >= sync)
                    {
                        SetClock(player, visit.Deadline);
                        sync = elapsed + 5000;
                    }
                    var (mask, notice) = VisitCountdown.Warnings(remaining, visit.Warnings);
                    if (notice != 0)
                    {
                        visits[uid] = visit = visit with { Warnings = mask };
                        Trace(player, $"warning threshold {notice}s", visit);
                        Tell(player, $"RetroTale: {VisitCountdown.Display(remaining)} remaining in Forgotten Township.");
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
            if (focus.Deadline == 0 && !focus.Matched) { tracker.Reset(); continue; }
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

    private void Enter(IServerPlayer player, BlockPos pos, FocusEntity focus)
    {
        bool opening = focus.Deadline == 0;
        PrepareTownship();
        long now = Now;
        long deadline = VisitCountdown.LinkDeadline(focus.Deadline, now);
        if (deadline <= now) { focus.Expire(now); return; }

        var uid = player.PlayerUID;
        var original = focus.Pos;
        var visit = new ReturnVisit(original.X, original.Y, original.Z, original.dimension, deadline);
        Trace(player, $"original DT [{At(original.dimension, original.X, original.Y, original.Z)}] sampled feet [{At(pos.dimension, pos.X, pos.Y, pos.Z)}]", visit);
        var consumed = opening ? focus.Open(deadline) : null;
        var previous = visits.GetValueOrDefault(uid);
        if (opening && consumed == null) return;
        visit = visit with { LinkId = focus.LinkId };
        visits[uid] = visit;
        lastClock.Remove(uid);
        Trace(player, opening ? "opening shared link" : "re-entry using existing shared link", visit);
        bool moved = false;
        try { moved = manifold.Transitions.TryTeleportPlayer(player, TownshipCode); }
        finally
        {
            if (!moved)
            {
                if (previous == null) visits.Remove(uid); else visits[uid] = previous;
                Trace(player, "entry rejected; restored previous state", previous);
                if (consumed != null) focus.Cancel(consumed);
            }
        }
        if (!moved) return;
        if (opening) focus.MarkDirty();
        SaveVisits();

    }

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
        if (reason == ReturnReason.Expiry && player.Entity.Pos.Dimension == township)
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
