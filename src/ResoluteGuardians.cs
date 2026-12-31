using System.Text.Json;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.Essentials;
using Vintagestory.GameContent;

namespace RetroTale;

public sealed class EntityResoluteGuardian : EntityAgent
{
    private bool healthChecked;
    private TemporalSmite? smite;
    private string Role => Properties?.Attributes?["retrotaleGuardianRole"].AsString() ?? "";
    public override bool ApplyGravity => Role != "arch" || !Alive;

    internal void BeginSmite(Entity victim) => smite = new TemporalSmite(victim.Pos.XYZ.Clone(), Pos.Dimension);

    public override bool ReceiveDamage(DamageSource source, float damage)
    {
        if (source.Type is EnumDamageType.BluntAttack or EnumDamageType.SlashingAttack or EnumDamageType.PiercingAttack or EnumDamageType.Tearing)
            damage *= Role switch { "tungster" => .8f, "seraph" => .85f, _ => 1f };
        return base.ReceiveDamage(source, damage);
    }

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side == EnumAppSide.Server && Alive && Role == "arch")
        {
            GroundHover.Update(this);
            if (smite != null && !smite.Tick(dt, this)) smite = null;
            if (!healthChecked && GetBehavior<EntityBehaviorHealth>() is { } health)
            {
                healthChecked = true;
                int minimum = Properties.Attributes?["retrotaleArchMinHealth"].AsInt(0) ?? 0;
                float extra = minimum - health.BaseMaxHealth;
                if (extra > 0)
                {
                    float fraction = health.MaxHealth > 0 ? GameMath.Clamp(health.Health / health.MaxHealth, 0, 1) : 1;
                    health.BaseMaxHealth += extra;
                    health.MaxHealth += extra;
                    health.Health = health.MaxHealth * fraction;
                }
            }
        }
        if (World.Side == EnumAppSide.Client && WatchedAttributes.GetBool("retrotale-gold-apparition"))
            RenderColor = ColorUtil.ToRgba(255, 255, 203, 81);
    }
}

public sealed class ResoluteGuardians : ModSystem
{
    internal const string RoleKey = "retrotale-evergrowth-guardian";
    internal const string HostileKey = "retrotale-resolute-hostile";
    private const string SaveKey = "retrotale-resolute-hostility-v1";
    private readonly Harmony patch = new("retrotale.resolute-guardians");
    private static ResoluteGuardians? current;
    private readonly Dictionary<long, Activity> activity = [];
    private readonly Dictionary<(int Dimension, string Player), long> gearProvocations = [];
    private readonly ValkoyevRecovery recovery = new();
    private readonly Dictionary<(int Dimension, string Player), long> lastChest = [];
    private HashSet<string> enemies = new(StringComparer.Ordinal);
    private ICoreServerAPI api = null!;
    private RetroSystem retro = null!;

    private sealed class Activity(EntityAgent guard)
    {
        internal readonly WaypointsTraverser Walker = new(guard, EnumAICreatureType.LandCreature);
        internal string? Following;
        internal long FollowUntil;
        internal float PathCooldown;
        internal float AttackCooldown;
        internal float GreetingCooldown;
        internal int Attacks;
    }

    public override void Start(ICoreAPI api)
    {
        api.RegisterEntity("RetroTaleResoluteGuardian", typeof(EntityResoluteGuardian));
        api.RegisterEntity("RetroTaleArchSpear", typeof(EntityArchSpear));
        patch.Patch(AccessTools.DeclaredMethod(typeof(ItemTemporalGear), nameof(ItemTemporalGear.OnHeldInteractStart)),
            prefix: new HarmonyMethod(typeof(ResoluteGuardians), nameof(BeforeGearUse)));
        patch.Patch(AccessTools.DeclaredMethod(typeof(ItemTemporalGear), nameof(ItemTemporalGear.OnHeldInteractStop)),
            prefix: new HarmonyMethod(typeof(ResoluteGuardians), nameof(BeforeGearBreak)));
    }

    public override void StartServerSide(ICoreServerAPI server)
    {
        api = server;
        current = this;
        retro = api.ModLoader.GetModSystem<RetroSystem>();
        api.Event.SaveGameLoaded += () =>
        {
            var bytes = api.WorldManager.SaveGame.GetData(SaveKey);
            if (bytes != null) enemies = JsonSerializer.Deserialize<HashSet<string>>(bytes) ?? new(StringComparer.Ordinal);
        };
        api.Event.GameWorldSave += () => api.WorldManager.SaveGame.StoreData(SaveKey, JsonSerializer.SerializeToUtf8Bytes(enemies));
        api.Event.RegisterGameTickListener(Tick, 120);
        api.Event.RegisterGameTickListener(_ => recovery.Tick(api.World), 50);
        api.Event.CanUseBlock += (player, selection) =>
        {
            // The Divine Altar stands in a restricted dimension and takes a Temporal Gear as its offering.
            if (selection?.Position is { } used && api.World.BlockAccessor.GetBlock(used) is CombatShrineBlock) return true;
            if (player.InventoryManager.ActiveHotbarSlot.Itemstack?.Collectible is not ItemTemporalGear ||
                !retro.RestrictsTemporalGears(player.Entity.Pos.Dimension)) return true;
            ProvokeWithGear(player);
            return false;
        };
        api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, InstallTemporalFieldExemption);
        patch.Patch(AccessTools.DeclaredMethod(typeof(Entity), nameof(Entity.ReceiveDamage)),
            postfix: new HarmonyMethod(typeof(ResoluteGuardians), nameof(AfterDamage)));
        patch.Patch(AccessTools.DeclaredMethod(typeof(InventoryBase), nameof(InventoryBase.Open), [typeof(IPlayer)]),
            prefix: new HarmonyMethod(typeof(ResoluteGuardians), nameof(BeforeOpen)),
            postfix: new HarmonyMethod(typeof(ResoluteGuardians), nameof(AfterOpen)));
    }

    private static bool BeforeGearUse(EntityAgent __1, ref EnumHandHandling __5)
    {
        if (__1 is not EntityPlayer { Player: { } player }) return true;
        int dimension = __1.Pos.Dimension;
        bool forbidden = __1.World.Side == EnumAppSide.Server
            ? current?.retro.RestrictsTemporalGears(dimension) == true
            : __1.WatchedAttributes.GetInt(RetroSystem.GearRestrictedDimension, -1) == dimension;
        if (!forbidden) return true;
        __5 = EnumHandHandling.PreventDefault;
        if (player is IServerPlayer server && __1.World.Side == EnumAppSide.Server)
            current?.ProvokeWithGear(server);
        return false;
    }

    private static bool BeforeGearBreak(EntityAgent __2)
    {
        if (__2.World.Side != EnumAppSide.Server || __2 is not EntityPlayer { Player: IServerPlayer player } ||
            current is not { } mod || !mod.retro.RestrictsTemporalGears(__2.Pos.Dimension)) return true;
        mod.ProvokeWithGear(player);
        return false;
    }

    internal void ProvokeWithGear(IServerPlayer player)
    {
        var victim = player.Entity;
        int dimension = victim.Pos.Dimension;
        var key = (dimension, player.PlayerUID);
        long now = RetroSystem.Now;
        if (gearProvocations.GetValueOrDefault(key) > now) return;
        gearProvocations[key] = now + 1000;
        player.SendIngameError("retrotale-temporal-gear", "The Temporal Gear fails. The inhabitants turn on you.");
        if (retro.ResoluteDestination(dimension) != null) Anger(player);

        var provocation = new DamageSource { Source = EnumDamageSource.Entity, SourceEntity = victim };
        foreach (var npc in api.World.LoadedEntities.Values.OfType<EntityAgent>())
        {
            if (npc is EntityPlayer || !npc.Alive || npc.Pos.Dimension != dimension ||
                npc.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager is not { } tasks) continue;
            tasks.OnEntityHurt(provocation, 1);
            tasks.Notify("seekEntity", victim);
        }
    }

    private static void AfterDamage(Entity __instance, DamageSource __0, float __1, bool __result)
    {
        if (!__result || __1 <= 0 || __instance.World.Side != EnumAppSide.Server ||
            !__instance.WatchedAttributes.HasAttribute(RoleKey) ||
            __0?.GetCauseEntity() is not EntityPlayer { Player: { } player }) return;
        current?.Anger(player);
    }

    private void InstallTemporalFieldExemption()
    {
        var temporalField = AccessTools.TypeByName("TemporalField.TemporalFieldModSystem");
        if (temporalField == null) return;
        foreach (var type in temporalField.Assembly.GetTypes())
        {
            var filter = AccessTools.DeclaredMethod(type, "ShouldAffectCode", [typeof(AssetLocation)]);
            if (filter?.ReturnType != typeof(bool)) continue;
            patch.Patch(filter, postfix: new HarmonyMethod(typeof(ResoluteGuardians), nameof(KeepArchvalkoyevExempt)));
            return;
        }
    }

    private static void KeepArchvalkoyevExempt(AssetLocation __0, ref bool __result)
    {
        if (__0 is { Domain: "retrotale", Path: "archvalkoyev" }) __result = false;
    }

    private static void BeforeOpen(InventoryBase __instance, IPlayer __0, out bool __state) =>
        __state = __instance.HasOpened(__0);

    private static void AfterOpen(InventoryBase __instance, IPlayer __0, bool __state)
    {
        if (__state || __0 is not IServerPlayer player || __instance.Pos == null || current == null ||
            current.api.World.BlockAccessor.GetBlockEntity(__instance.Pos) is not BlockEntityGenericTypedContainer) return;
        current.ObserveChest(player, __instance.Pos);
    }

    private void ObserveChest(IServerPlayer player, BlockPos pos)
    {
        if (!retro.IsEvergrowth(pos.dimension) || player.Entity.Pos.Dimension != pos.dimension) return;
        var point = new Vec3d(pos.X + .5, pos.InternalY + .5, pos.Z + .5);
        var observers = Guards(pos.dimension).Where(g =>
        {
            string role = g.WatchedAttributes.GetString(RoleKey);
            return (role is "seraph" or "valk") && g.Pos.XYZ.SquareDistanceTo(point) <= (role == "seraph" ? 64 : 144);
        }).ToArray();
        if (observers.Length == 0) return;
        var key = (pos.dimension, player.PlayerUID);
        long now = RetroSystem.Now;
        if (lastChest.TryGetValue(key, out long previous) && now - previous < 600_000)
        {
            Anger(player);
            lastChest.Remove(key);
            return;
        }
        lastChest[key] = now;
        foreach (var observer in observers)
        {
            var state = State(observer);
            state.Following = player.PlayerUID;
            state.FollowUntil = now + 600_000;
        }
    }

    internal void Anger(IPlayer player)
    {
        if (enemies.Add(player.PlayerUID))
            api.WorldManager.SaveGame.StoreData(SaveKey, JsonSerializer.SerializeToUtf8Bytes(enemies));
    }

    internal void Clear(int dimension)
    {
        foreach (var key in lastChest.Keys.Where(key => key.Dimension == dimension).ToArray()) lastChest.Remove(key);
    }

    internal void Arrival(EntityAgent guard, string role)
    {
        guard.WatchedAttributes.SetString(RoleKey, role);
        if (role != "arch") return;
        guard.WatchedAttributes.SetBool("retrotale-wardingimmune", true);
        if (api.World.Rand.Next(20) == 0)
        {
            guard.WatchedAttributes.SetBool("retrotale-gold-apparition", true);
            Flash(guard.Pos.XYZ, 40);
        }
        foreach (var entity in api.World.GetEntitiesAround(guard.Pos.XYZ, 30, 30, e =>
            e.Alive && e.Pos.Dimension == guard.Pos.Dimension && e.Pos.XYZ.SquareDistanceTo(guard.Pos.XYZ) <= 900 &&
            VoidRifts.IsRust(e.Code)))
            entity.Die(EnumDespawnReason.Death);
    }

    private IEnumerable<EntityAgent> Guards(int dimension) => api.World.LoadedEntities.Values.OfType<EntityAgent>()
        .Where(entity => entity.Alive && entity.Pos.Dimension == dimension && entity.WatchedAttributes.HasAttribute(RoleKey));

    private Activity State(EntityAgent guard)
    {
        if (!activity.TryGetValue(guard.EntityId, out var state))
            activity[guard.EntityId] = state = new Activity(guard);
        return state;
    }

    private void Tick(float dt)
    {
        long now = RetroSystem.Now;
        foreach (var key in gearProvocations.Keys.Where(key => gearProvocations[key] + 60000 < now).ToArray())
            gearProvocations.Remove(key);
        var online = api.World.AllOnlinePlayers.Where(p => p.Entity is { Alive: true, Teleporting: false }).ToLookup(p => p.Entity.Pos.Dimension);
        var touched = new HashSet<long>();
        foreach (var party in online)
        {
            string? home = retro.ResoluteDestination(party.Key);
            if (home == null) continue;
            foreach (var guard in Guards(party.Key))
            {
                touched.Add(guard.EntityId);
                var state = State(guard);
                if (recovery.IsRecovering(guard))
                {
                    if (state.Walker.Active) state.Walker.Stop();
                    guard.AnimManager.StopAnimation("walk");
                    continue;
                }
                state.PathCooldown -= dt;
                state.AttackCooldown -= dt;
                state.GreetingCooldown -= dt;
                string role = guard.WatchedAttributes.GetString(RoleKey);
                var target = party.Where(player => enemies.Contains(player.PlayerUID) &&
                        (gearProvocations.ContainsKey((party.Key, player.PlayerUID)) ||
                            player.Entity.Pos.XYZ.SquareDistanceTo(guard.Pos.XYZ) < 625))
                    .MinBy(player => player.Entity.Pos.XYZ.SquareDistanceTo(guard.Pos.XYZ));
                bool hostile = target != null;
                if (state.FollowUntil > RetroSystem.Now && target == null)
                    target = party.FirstOrDefault(p => p.PlayerUID == state.Following);
                if (target == null)
                {
                    if (state.Walker.Active) state.Walker.Stop();
                    guard.AnimManager.StopAnimation("walk");
                    if (role == "seraph" && state.GreetingCooldown <= 0 &&
                        party.Any(p => p.Entity.Pos.XYZ.SquareDistanceTo(guard.Pos.XYZ) < 36))
                    {
                        state.GreetingCooldown = 45;
                        api.World.PlaySoundAt(new AssetLocation("game:sounds/voice/harp/1"), guard, null, false, 12, .5f);
                    }
                    continue;
                }
                var victim = target.Entity;
                double distance = victim.Pos.XYZ.SquareDistanceTo(guard.Pos.XYZ);
                if (distance > (hostile ? 5 : 16) && state.PathCooldown <= 0)
                {
                    state.PathCooldown = .9f;
                    state.Walker.NavigateTo_Async(victim.Pos.XYZ, hostile ? .032f : .024f, 2,
                        () => guard.AnimManager.StopAnimation("walk"), () => guard.AnimManager.StopAnimation("walk"),
                        null, 750);
                    guard.AnimManager.StartAnimation("walk");
                }
                if (distance <= (hostile ? 5 : 16) && state.Walker.Active)
                {
                    state.Walker.Stop();
                    guard.AnimManager.StopAnimation("walk");
                }
                state.Walker.OnGameTick(dt);
                if (hostile && state.AttackCooldown <= 0 && (distance < 8 || role == "arch" && distance < 144) &&
                    ClearLine(guard, victim)) Attack(guard, victim, state, role);
            }
        }
        foreach (long id in activity.Keys.Where(id => !touched.Contains(id)).ToArray())
        {
            activity[id].Walker.Stop();
            activity.Remove(id);
        }
    }

    internal static bool IsHighArch(Entity entity) => entity.Code is
        { Domain: "rustremover", Path: "archvalkoyev-creation" or "archvalkoyev-light" or "archvalkoyev-life" or "archvalkoyev-time" };

    private void Attack(EntityAgent guard, EntityPlayer victim, Activity state, string role)
    {
        state.AttackCooldown = role == "arch" ? 5 : 2;
        state.Attacks++;
        guard.AnimManager.StartAnimation("attack");
        if (state.Attacks % 5 == 0 && guard is EntityResoluteGuardian high && IsHighArch(high))
        {
            high.BeginSmite(victim);
        }
        else if (role == "arch" && state.Attacks % 4 == 0)
        {
            if (victim.GetBehavior<EntityBehaviorHealth>() is { Health: > 1 } health)
                health.Health = Math.Max(1, health.Health * .5f);
            Flash(victim.Pos.XYZ, 36);
        }
        else if (role == "arch" && state.Attacks % 2 == 1)
        {
            if (api.World.ClassRegistry.CreateEntity(api.World.GetEntityType(new AssetLocation("retrotale:arch-spear"))) is EntityArchSpear spear)
            {
                spear.SetFlight(guard, victim);
                api.World.SpawnEntity(spear);
            }
        }
        else
        {
            if (role == "arch") Flash(victim.Pos.XYZ, 22);
            victim.ReceiveDamage(new DamageSource { Source = EnumDamageSource.Entity, SourceEntity = guard,
                Type = role == "arch" ? EnumDamageType.Electricity : EnumDamageType.BluntAttack, DamageTier = 2 },
                role switch { "arch" => IsHighArch(guard) ? 11 : 10, "tungster" => 8, _ => 4 });
        }
    }

    private void Flash(Vec3d pos, int count)
    {
        api.World.SpawnParticles(new SimpleParticleProperties(count, 12, ColorUtil.ToRgba(235, 247, 207, 91),
            pos.AddCopy(-.2, 0, -.2), pos.AddCopy(.2, 3, .2), new Vec3f(-.08f, .04f, -.08f),
            new Vec3f(.08f, .4f, .08f), .65f, 0f, .08f, .19f, EnumParticleModel.Quad)
        { LightEmission = ColorUtil.ToRgba(255, 255, 208, 117) });
    }

    internal static bool ClearLine(Entity guard, Entity victim)
    {
        var start = guard.Pos.XYZ.AddCopy(0, 1, 0);
        var end = victim.Pos.XYZ.AddCopy(0, 1, 0);
        int steps = Math.Max(2, (int)Math.Ceiling(start.DistanceTo(end) * 2));
        for (int i = 1; i < steps; i++)
        {
            double f = i / (double)steps;
            var pos = new BlockPos(0).SetAndCorrectDimension(new Vec3d(start.X + (end.X - start.X) * f,
                start.Y + (end.Y - start.Y) * f, start.Z + (end.Z - start.Z) * f));
            if (guard.World.BlockAccessor.GetBlock(pos).SideSolid.All) return false;
        }
        return true;
    }

    public override void Dispose()
    {
        if (current == this) current = null;
        patch.UnpatchAll(patch.Id);
    }
}
