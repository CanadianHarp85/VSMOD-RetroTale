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
    public sealed record Visit(int X, int Y, int Z, int Dimension, long Deadline, int Warnings = 0);

    public override double ExecuteOrder() => 1.1;
    public override void Start(ICoreAPI core)
    {
        core.RegisterBlockClass("RetroTalePlatform", typeof(Platform));
        core.RegisterBlockEntityClass("RetroTaleFocus", typeof(FocusEntity));
    }

    public override void StartServerSide(ICoreServerAPI sapi)
    {
        api = sapi;
        manifold = sapi.GetManifoldServer(this) ?? throw new InvalidOperationException("RetroTale requires Manifold 0.6.1.");
        var worldgen = new Township();
        manifold.Registry.ColumnGenerated += worldgen.StockChest;
        township = manifold.Registry.Define(TownshipCode).WithWorldgen(worldgen)
            .WithFixedSpawn(new BlockPos(Township.X, Township.Floor + 1, Township.Z, 0))
            .WithGenerationRadius(1).WithRespawnBehavior(RespawnBehavior.Overworld).RegisterStatic().InternalId;
        death = new TownshipDeath(township);
        api.Event.SaveGameLoaded += () =>
        {
            var data = api.WorldManager.SaveGame.GetData(SaveKey);
            if (data != null) visits = JsonSerializer.Deserialize<Dictionary<string, Visit>>(data) ?? new();
        };
        api.Event.GameWorldSave += () => api.WorldManager.SaveGame.StoreData(SaveKey, JsonSerializer.SerializeToUtf8Bytes(visits));
        api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, PrepareTownship);
        api.Event.PlayerLeave += player => trackers.Remove(player.PlayerUID);
        api.Event.RegisterGameTickListener(Tick, 50);
    }

    public override void Dispose() => death?.Dispose();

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
                if (!inside && !entity.Teleporting) visits.Remove(uid);
                if (inside && !entity.Teleporting)
                {
                    if (visit.Deadline <= now) { Return(player, visit, true); tracker.Reset(); continue; }
                    int mask = visit.Warnings;
                    int notice = 0;
                    var thresholds = VisitRules.WarningThresholds;
                    for (int i = 0; i < thresholds.Length; i++)
                        if ((mask & (1 << i)) == 0 && visit.Deadline - now <= thresholds[i] * 1000L)
                        {
                            mask |= 1 << i;
                            notice = thresholds[i];
                        }
                    if (notice != 0)
                    {
                        visits[uid] = visit = visit with { Warnings = mask };
                        Tell(player, $"RetroTale: {(notice >= 60 ? $"{notice / 60} min" : $"{notice} s")} remaining.");
                    }
                }
            }

            if (entity.Teleporting || !entity.Controls.Sneak || !entity.OnGround)
            {
                tracker.Reset();
                continue;
            }
            var feet = new BlockPos((int)Math.Floor(pos.X), (int)Math.Floor(pos.Y - .05), (int)Math.Floor(pos.Z), pos.Dimension);
            var block = api.World.BlockAccessor.GetBlock(feet);
            string key = $"{feet.dimension}/{feet.X}/{feet.Y}/{feet.Z}";
            if (inside && block.Code == PadCode)
            {
                if (tracker.Update(ReturnSession, key, true, elapsed)) Return(player, visit, false);
                continue;
            }
            if (pos.Dimension != 0 || block.Code != PlatformCode ||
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
        long deadline = opening ? Now + 11 * 60_000L : focus.Deadline;
        PrepareTownship();
        if (opening) deadline = Now + 11 * 60_000L;
        else if (deadline <= Now) { focus.Expire(Now); return; }

        var uid = player.PlayerUID;
        var visit = new Visit(pos.X, pos.Y, pos.Z, pos.dimension, deadline);
        var consumed = opening ? focus.Open(deadline) : null;
        visits[uid] = visit;
        bool moved = false;
        try { moved = manifold.Transitions.TryTeleportPlayer(player, TownshipCode); }
        finally
        {
            if (!moved)
            {
                visits.Remove(uid);
                if (consumed != null) focus.Cancel(consumed);
            }
        }
        if (!moved) return;
        if (opening) focus.MarkDirty();
        Tell(player, "RetroTale: Forgotten Township. You have 11 minutes. If you die here you keep your items (except falling into the Void).");
    }

    private void Return(IServerPlayer player, Visit? visit, bool expired)
    {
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
        if (moved) visits.Remove(player.PlayerUID);
    }

    private static void Tell(IServerPlayer player, string text) => player.SendMessage(GlobalConstants.GeneralChatGroup, text, EnumChatType.Notification);
}
