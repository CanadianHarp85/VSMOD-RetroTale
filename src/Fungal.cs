using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace RetroTale;

public sealed class FungalConfig
{
    public bool Enabled { get; set; } = true;
    /// <summary>Seconds between spawn checks per player.</summary>
    public float CheckIntervalSeconds { get; set; } = 60f;
    /// <summary>Chance per check that a new hole opens near a player.</summary>
    public float HoleChancePerCheck { get; set; } = 0.03f;
    public int MaxHolesNearPlayer { get; set; } = 1;
    public float SurfaceShare { get; set; } = 0.5f;
    public float MinLifetimeHours { get; set; } = 24f;
    public float MaxLifetimeHours { get; set; } = 72f;
    public int MaxMushrooms { get; set; } = 16;
    public int MushroomRadius { get; set; } = 5;
    public int MaxMobsNearHole { get; set; } = 4;
    public float MobReleaseSeconds { get; set; } = 45f;
    public float PlayerActivationRange { get; set; } = 48f;
    public float GlirtWeight { get; set; } = 0.4f;
    public float TiollicWeight { get; set; } = 0.2f;
}

/// <summary>A ground rift that grows mushrooms and releases fungal folk until it closes.</summary>
public sealed class EntityFungalHole : Entity
{
    internal static FungalConfig Config = new();
    private static readonly string[] Mushrooms =
        { "fieldmushroom", "chanterelle", "puffball", "greencrackedrussula", "violetwebcap", "blacktrumpet", "witchhat" };

    private float growAccum, mobAccum, checkAccum;

    public override bool IsInteractable => false;
    public override bool ApplyGravity => false;
    public override bool StoreWithChunk => true;

    public double ClosesAtHours
    {
        get => WatchedAttributes.GetDouble("retrotale-closeat");
        set => WatchedAttributes.SetDouble("retrotale-closeat", value);
    }

    public int Grown
    {
        get => WatchedAttributes.GetInt("retrotale-grown");
        set => WatchedAttributes.SetInt("retrotale-grown", value);
    }

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side == EnumAppSide.Client) { ClientSpores(); return; }
        if (!Alive) return;

        checkAccum += dt;
        if (checkAccum < 1f) return;
        float step = checkAccum;
        checkAccum = 0;

        if (ClosesAtHours <= 0)
            ClosesAtHours = World.Calendar.TotalHours + Config.MinLifetimeHours +
                            World.Rand.NextDouble() * Math.Max(0, Config.MaxLifetimeHours - Config.MinLifetimeHours);
        if (World.Calendar.TotalHours >= ClosesAtHours) { Close(); return; }

        if (World.NearestPlayer(Pos.X, Pos.Y, Pos.Z) is not { } near ||
            near.Entity.Pos.DistanceTo(Pos.XYZ) > Config.PlayerActivationRange) return;

        growAccum += step;
        if (growAccum >= 8f) { growAccum = 0; TryGrowMushroom(); }
        mobAccum += step;
        if (mobAccum >= Config.MobReleaseSeconds) { mobAccum = 0; TryRelease(); }
    }

    public void Close()
    {
        World.PlaySoundAt(new AssetLocation("game:sounds/effect/translocate-breakdimension"), this, null, true, 24, 0.6f);
        Die(EnumDespawnReason.Removed);
    }

    private void TryGrowMushroom()
    {
        if (Grown >= Config.MaxMushrooms) return;
        var ba = World.BlockAccessor;
        int r = Config.MushroomRadius;
        var rand = World.Rand;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            int dx = rand.Next(-r, r + 1), dz = rand.Next(-r, r + 1);
            if (dx * dx + dz * dz < 4) continue; // keep the mouth clear
            var pos = Pos.AsBlockPos.Add(dx, 3, dz);
            for (int dy = 0; dy < 7; dy++, pos.Y--)
            {
                if (ba.GetBlock(pos).Replaceable < 6000 || ba.GetBlock(pos, BlockLayersAccess.Fluid).Id != 0) continue;
                var below = ba.GetBlock(pos.DownCopy());
                if (!below.SideSolid[BlockFacing.UP.Index] || below.Replaceable >= 6000 || below.Fertility <= 0) continue;
                var block = ba.GetBlock(new AssetLocation("game:mushroom-" + Mushrooms[rand.Next(Mushrooms.Length)] + "-normal"));
                if (block == null) return;
                ba.SetBlock(block.Id, pos);
                ba.TriggerNeighbourBlockUpdate(pos);
                Grown++;
                return;
            }
        }
    }

    private void TryRelease()
    {
        int nearby = World.GetEntitiesAround(Pos.XYZ, 24, 12, e => e.Alive && IsFungal(e)).Length;
        if (nearby >= Config.MaxMobsNearHole) return;
        string? code = PickMob();
        if (code == null) return;
        var pos = Pos.AsBlockPos.Up();
        if (code == "tiollic" && !HasHeadroom(pos, 4))
        {
            if (Config.GlirtWeight <= 0) return;
            code = "glirt";
        }
        if (!HasHeadroom(pos, 2)) return;
        SpawnMob(code, Pos.X + (World.Rand.NextDouble() - 0.5), Pos.Y + 0.1, Pos.Z + (World.Rand.NextDouble() - 0.5));
    }

    internal static bool IsFungal(Entity e) => e.Properties.Attributes?["retrotaleFungal"].AsBool() == true;

    private string? PickMob()
    {
        float glirt = float.IsFinite(Config.GlirtWeight) ? Math.Max(0, Config.GlirtWeight) : 0;
        float tiollic = float.IsFinite(Config.TiollicWeight) ? Math.Max(0, Config.TiollicWeight) : 0;
        double total = (double)glirt + tiollic;
        if (total == 0) return null;
        return World.Rand.NextDouble() * total < glirt ? "glirt" : "tiollic";
    }

    private bool HasHeadroom(BlockPos pos, int height)
    {
        var p = pos.Copy();
        for (int i = 0; i < height; i++, p.Y++)
            if (World.BlockAccessor.GetBlock(p).CollisionBoxes is { Length: > 0 }) return false;
        return true;
    }

    internal Entity? SpawnMob(string code, double x, double y, double z)
    {
        var type = World.GetEntityType(new AssetLocation("retrotale", code));
        if (type == null) return null;
        var mob = World.ClassRegistry.CreateEntity(type);
        mob.Pos.SetPos(x, y, z);
        mob.Pos.Dimension = Pos.Dimension;
        mob.Pos.Yaw = (float)(World.Rand.NextDouble() * GameMath.TWOPI);
        World.SpawnEntity(mob);
        return mob;
    }

    private void ClientSpores()
    {
        if (World.Rand.NextDouble() > 0.35) return;
        var rand = World.Rand;
        var props = new SimpleParticleProperties(1, 2,
            ColorUtil.ToRgba(180, 170 + rand.Next(60), 210, 140),
            new Vec3d(Pos.X - 0.9, Pos.Y + 0.05, Pos.Z - 0.9), new Vec3d(Pos.X + 0.9, Pos.Y + 0.2, Pos.Z + 0.9),
            new Vec3f(-0.05f, 0.15f, -0.05f), new Vec3f(0.05f, 0.45f, 0.05f), 2.5f, -0.01f, 0.15f, 0.35f,
            EnumParticleModel.Quad);
        props.WindAffected = true;
        props.SizeEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, -0.1f);
        World.SpawnParticles(props);
    }
}

/// <summary>Opens fungal holes near players, on the surface or on cave floors.</summary>
public sealed class FungalSystem : ModSystem
{
    private const string ConfigFile = "retrotale-fungal.json";
    private static readonly AssetLocation HoleCode = new("retrotale", "fungalhole");
    private ICoreServerAPI api = null!;

    public override void Start(ICoreAPI core)
    {
        core.RegisterEntity("RetroTaleFungalHole", typeof(EntityFungalHole));
        core.RegisterEntity("RetroTaleVoidHole", typeof(EntityVoidHole));
    }

    public override void StartServerSide(ICoreServerAPI sapi)
    {
        api = sapi;
        try
        {
            EntityFungalHole.Config = sapi.LoadModConfig<FungalConfig>(ConfigFile) ?? new FungalConfig();
            sapi.StoreModConfig(EntityFungalHole.Config, ConfigFile);
        }
        catch (Exception ex)
        {
            Mod.Logger.Warning("Could not read {0}, using defaults: {1}", ConfigFile, ex.Message);
            EntityFungalHole.Config = new FungalConfig();
        }

        int ms = (int)(Math.Max(5f, EntityFungalHole.Config.CheckIntervalSeconds) * 1000);
        sapi.Event.RegisterGameTickListener(_ => Check(), ms, ms);

        sapi.ChatCommands.Create("voidhole")
            .WithDescription("Open a Void Hole at your feet")
            .RequiresPrivilege(Privilege.controlserver).RequiresPlayer()
            .HandleWith(args =>
            {
                var pos = args.Caller.Entity.Pos;
                var type = sapi.World.GetEntityType(new AssetLocation("retrotale", "voidhole"));
                if (type == null) return TextCommandResult.Error("Could not open a Void Hole.");
                var hole = sapi.World.ClassRegistry.CreateEntity(type);
                hole.Pos.SetPos(pos.X, pos.Y, pos.Z);
                hole.Pos.Dimension = pos.Dimension;
                hole.Pos.Yaw = pos.Yaw;
                sapi.World.SpawnEntity(hole);
                return TextCommandResult.Success("A Void Hole opens.");
            });

        sapi.ChatCommands.Create("fungalhole")
            .WithDescription("Open a fungal hole at your feet, or close holes near you")
            .RequiresPrivilege(Privilege.controlserver).RequiresPlayer()
            .WithArgs(sapi.ChatCommands.Parsers.OptionalWord("action"))
            .HandleWith(args =>
            {
                var entity = args.Caller.Entity;
                if ((args[0] as string) == "close")
                {
                    int n = 0;
                    foreach (var e in Holes(entity.Pos.XYZ, 64)) { ((EntityFungalHole)e).Close(); n++; }
                    return TextCommandResult.Success($"Closed {n} fungal hole(s).");
                }
                var pos = entity.Pos.AsBlockPos;
                return Open(pos.X + 0.5, pos.Y + 0.02, pos.Z + 0.5, entity.Pos.Dimension) != null
                    ? TextCommandResult.Success("A fungal hole opens.")
                    : TextCommandResult.Error("Could not open a fungal hole.");
            });
    }

    internal Entity[] Holes(Vec3d at, float range) =>
        api.World.GetEntitiesAround(at, range, range, e => e.Alive && e.Code.Equals(HoleCode));

    internal EntityFungalHole? Open(double x, double y, double z, int dim)
    {
        var type = api.World.GetEntityType(HoleCode);
        if (type == null) return null;
        var hole = (EntityFungalHole)api.World.ClassRegistry.CreateEntity(type);
        hole.Pos.SetPos(x, y, z);
        hole.Pos.Dimension = dim;
        hole.Pos.Yaw = (float)(api.World.Rand.NextDouble() * GameMath.TWOPI);
        api.World.SpawnEntity(hole);
        return hole;
    }

    private void Check()
    {
        var cfg = EntityFungalHole.Config;
        if (!cfg.Enabled) return;
        foreach (var player in api.World.AllOnlinePlayers)
        {
            var entity = player.Entity;
            if (entity == null || entity.Pos.Dimension != 0) continue;
            if (player.WorldData.CurrentGameMode == EnumGameMode.Spectator) continue;
            if (api.World.Rand.NextDouble() > cfg.HoleChancePerCheck) continue;
            if (Holes(entity.Pos.XYZ, 128).Length >= cfg.MaxHolesNearPlayer) continue;
            var spot = FindSpot(entity.Pos.AsBlockPos, api.World.Rand.NextDouble() < cfg.SurfaceShare);
            if (spot == null) continue;
            Open(spot.X + 0.5, spot.Y + 0.02, spot.Z + 0.5, 0);
            Mod.Logger.Notification("Fungal hole opened at {0}", spot);
        }
    }

    /// <summary>Finds an open 2x2 floor 24-64 blocks from the player.</summary>
    private BlockPos? FindSpot(BlockPos origin, bool surface)
    {
        var ba = api.World.BlockAccessor;
        var rand = api.World.Rand;
        for (int attempt = 0; attempt < 12; attempt++)
        {
            double angle = rand.NextDouble() * GameMath.TWOPI;
            int dist = 24 + rand.Next(41);
            int x = origin.X + (int)(Math.Cos(angle) * dist), z = origin.Z + (int)(Math.Sin(angle) * dist);
            var sample = new BlockPos(x, origin.Y, z, 0);
            if (!ba.IsValidPos(sample) || ba.GetChunkAtBlockPos(sample) == null) continue;
            int top = ba.GetRainMapHeightAt(x, z);
            if (surface)
            {
                var floor = new BlockPos(x, top + 1, z, 0);
                if (IsFloor(floor)) return floor;
                continue;
            }
            // Caves: scan down from a few blocks under the surface for air over solid ground.
            int fromY = Math.Min(top - 8, origin.Y + 16);
            for (int y = fromY; y > 4; y--)
            {
                var p = new BlockPos(x, y, z, 0);
                if (IsFloor(p)) return p;
            }
        }
        return null;
    }

    private bool IsFloor(BlockPos p)
    {
        var ba = api.World.BlockAccessor;
        for (int dx = 0; dx < 2; dx++)
        for (int dz = 0; dz < 2; dz++)
        {
            var at = p.AddCopy(dx, 0, dz);
            var block = ba.GetBlock(at);
            if (block.Replaceable < 6000 || block.IsLiquid() || ba.GetBlock(at, BlockLayersAccess.Fluid).Id != 0) return false;
            if (ba.GetBlock(at.UpCopy()).CollisionBoxes is { Length: > 0 }) return false;
            var below = ba.GetBlock(at.DownCopy());
            if (!below.SideSolid[BlockFacing.UP.Index] || below.IsLiquid()) return false;
        }
        return true;
    }
}
