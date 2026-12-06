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
    private readonly Dictionary<string, (long Sync, long Trace)> lastClock = new();
    private readonly HashSet<string> loadingRespawn = new();
    private const string SaveKey = "retrotale-visits-v1";
    private static readonly Guid ReturnSession = new("853c2610-3db7-434b-b4d5-cb04458b6782");
    private ICoreServerAPI api = null!;
    private IManifoldServer manifold = null!;
    private int township;
    private TownshipDeath? death;
    private bool generated;
    private Dictionary<string, Visit> visits = new();
    private readonly Dictionary<string, SneakTracker> trackers = new();
    internal static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    public sealed record Visit(int X, int Y, int Z, int Dimension, long Deadline, int Warnings = 0, bool RespawnPending = false);

    public override double ExecuteOrder() => 1.1;
    public override void Start(ICoreAPI core)
    {
        core.RegisterBlockClass("RetroTalePlatform", typeof(Platform));
        core.RegisterBlockEntityClass("RetroTaleFocus", typeof(FocusEntity));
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
            if (player.Entity.Pos.Dimension == township)
                Trace(player, "death", visits.GetValueOrDefault(player.PlayerUID));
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
            if (data != null) visits = JsonSerializer.Deserialize<Dictionary<string, Visit>>(data) ?? new();
            Mod.Logger.Notification("[visit debug] Loaded {0} visitor records", visits.Count);
        };
        api.Event.GameWorldSave += () => api.WorldManager.SaveGame.StoreData(SaveKey, JsonSerializer.SerializeToUtf8Bytes(visits));
        api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, PrepareTownship);
        api.Event.PlayerLeave += player =>
        {
            string uid = player.PlayerUID;
            trackers.Remove(uid);
            lastClock.Remove(uid);
            loadingRespawn.Remove(uid);
            if (visits.TryGetValue(uid, out var disconnected)) Trace(player, "disconnect; record retained", disconnected);
        };
        api.Event.RegisterGameTickListener(Tick, 50);
    }

    public override void Dispose()
    {
        if (manifold != null) manifold.Transitions.PlayerEntered -= OnEnteredDimension;
        death?.Dispose();
        hud?.Dispose();
    }

    private void OnEnteredDimension(object? sender, PlayerEnteredDimensionEventArgs e)
    {
        var player = e.Player;
        string uid = player.PlayerUID;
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
        if (e.IsRespawn)
        {
            visits[uid] = visit with { RespawnPending = true };
            Trace(player, "respawn committed; return anchor retained", visits[uid]);
            return;
        }
        visits.Remove(uid);
        Trace(player, "departure committed; record removed", visit);
    }

    private void SetClock(IServerPlayer player, long deadline) =>
        clockChannel.SendPacket(new CountdownPacket { DeadlineUnixMs = deadline, ServerUnixMs = Now }, player);

    private void Trace(IServerPlayer player, string action, Visit? visit)
    {
        string record = visit == null ? "missing" :
            $"origin={visit.Dimension}/{visit.X}/{visit.Y}/{visit.Z} deadline={visit.Deadline} remainingMs={VisitCountdown.Remaining(visit.Deadline, Now)} warnings={visit.Warnings} respawn={visit.RespawnPending}";
        Mod.Logger.Notification("[visit debug] {0}: {1} dim={2} teleporting={3} {4}", player.PlayerName, action,
            player.Entity?.Pos.Dimension, player.Entity?.Teleporting, record);
    }

    private void MoveRespawnBesidePlatform(IServerPlayer player, Visit visit)
    {
        string uid = player.PlayerUID;
        if (!loadingRespawn.Add(uid)) return;
        var at = new BlockPos(visit.X, visit.Y, visit.Z, visit.Dimension);
        var acc = api.World.BlockAccessor;
        if (at.dimension != 0 || !acc.IsValidPos(at))
        {
            visits.Remove(uid);
            loadingRespawn.Remove(uid);
            Trace(player, "invalid death anchor; retaining normal respawn", visit);
            return;
        }
        api.WorldManager.LoadChunkColumnPriority((at.X - 3) >> 5, (at.Z - 3) >> 5,
            (at.X + 3) >> 5, (at.Z + 3) >> 5, new ChunkLoadOptions
            {
                OnLoaded = () =>
                {
                    loadingRespawn.Remove(uid);
                    if (api.World.PlayerByUid(uid) != player || player.Entity is not { Alive: true } entity ||
                        entity.Pos.Dimension != 0 || entity.Teleporting ||
                        visits.GetValueOrDefault(uid) != visit) return;
                    // Use terrain around the saved coordinates, never the block entity or permanent spawn.
                    foreach (int dy in new[] { 0, -1, 1, -2, 2, -3, 3 })
                    for (int radius = 1; radius <= 3; radius++)
                    for (int dx = -radius; dx <= radius; dx++)
                    for (int dz = -radius; dz <= radius; dz++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != radius) continue;
                        var floor = new BlockPos(at.X + dx, at.Y + dy, at.Z + dz, 0);
                        var feet = floor.UpCopy();
                        if (!acc.IsValidPos(floor) || !acc.IsValidPos(feet.UpCopy()) ||
                            !acc.GetBlock(floor).SideSolid[BlockFacing.UP.Index] ||
                            acc.GetBlock(feet).Id != 0 || acc.GetBlock(feet.UpCopy()).Id != 0) continue;
                        entity.TeleportToDouble(feet.X + .5, feet.Y, feet.Z + .5);
                        visits.Remove(uid);
                        Trace(player, $"respawn beside saved coordinates at {feet}", visit);
                        return;
                    }
                    visits.Remove(uid);
                    Trace(player, "no clear landing beside saved coordinates; retaining normal respawn", visit);
                }
            });
    }

    private void Tick(float dt)
    {
        long now = Now, elapsed = api.World.ElapsedMilliseconds;
        foreach (var player in api.World.AllOnlinePlayers.OfType<IServerPlayer>())
        {
            if (player.Entity is not { Alive: true } entity) continue;
            string uid = player.PlayerUID;
            if (!trackers.TryGetValue(uid, out var tracker)) trackers[uid] = tracker = new();
            var pos = entity.Pos;
            bool inside = pos.Dimension == township;

            if (visits.TryGetValue(uid, out var visit))
            {
                if (!inside && visit.RespawnPending && pos.Dimension == 0 && !entity.Teleporting)
                {
                    MoveRespawnBesidePlatform(player, visit);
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
                if (inside && !visit.RespawnPending)
                {
                    long remaining = VisitCountdown.Remaining(visit.Deadline, now);
                    if (remaining == 0)
                    {
                        Return(player, visit, true);
                        tracker.Reset();
                        continue;
                    }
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
            if (entity.Teleporting || !entity.Controls.Sneak)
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
                        pos.Y - (pad.Y + 1), elapsed)) Return(player, visit, false);
                }
                else tracker.Reset();
                continue;
            }
            if (!entity.OnGround || pos.Dimension != 0 || block.Code != PlatformCode ||
                api.World.BlockAccessor.GetBlockEntity(feet) is not FocusEntity focus)
            {
                tracker.Reset();
                continue;
            }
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
        var visit = new Visit(pos.X, pos.Y, pos.Z, pos.dimension, deadline);
        var consumed = opening ? focus.Open(deadline) : null;
        var previous = visits.GetValueOrDefault(uid);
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

    }

    private void Return(IServerPlayer player, Visit? visit, bool expired)
    {
        Trace(player, expired ? "deadline extraction triggered" : "return pad triggered", visit);
        if (expired)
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
        bool moved = manifold.Transitions.TryReturnPlayer(player);
        if (!moved && visit is { Dimension: 0 })
        {
            var at = new BlockPos(visit.X, visit.Y, visit.Z, 0);
            if (api.World.BlockAccessor.IsValidPos(at))
                moved = manifold.Transitions.TryTeleportPlayer(player, Overworld, new TransitionOptions { OverridePosition = at.UpCopy() });
        }
        if (!moved)
        {
            var spawn = api.World.DefaultSpawnPosition;
            moved = manifold.Transitions.TryTeleportPlayer(player, Overworld,
                new TransitionOptions { OverridePosition = new BlockPos((int)spawn.X, (int)spawn.Y, (int)spawn.Z, 0) });
        }
        if (moved)
        {
            visits.Remove(player.PlayerUID);
            lastClock.Remove(player.PlayerUID);
            SetClock(player, 0);
        }
    }

    private static void Tell(IServerPlayer player, string text) => player.SendMessage(GlobalConstants.GeneralChatGroup, text, EnumChatType.Notification);
}
