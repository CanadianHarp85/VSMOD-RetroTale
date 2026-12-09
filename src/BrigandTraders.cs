using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace RetroTale;

internal sealed class BrigandTraders : IDisposable
{
    internal const string HideKey = "retrotaleBrigandHide";
    internal const string ChiefKey = "retrotaleChieftain";
    private readonly Harmony patch = new("retrotale.brigand-traders");
    private static readonly JsonObject Inventory = JsonObject.FromJson("""{"code":"villagerinventory"}""");
    private static readonly JsonObject WolfCombat = JsonObject.FromJson("""
        {"code":"taskai","aiCreatureType":"LandCreature","aitasks":[
            {"code":"meleeattack","entityCodes":["player"],"priority":2.1,"damage":8,"damageTier":2,
             "damageType":"SlashingAttack","slot":1,"mincooldown":500,"maxcooldown":1500,
             "attackDurationMs":1200,"damagePlayerAtMs":900,"animation":"Attack","animationSpeed":1.5},
            {"code":"fleeentity","entityCodes":["player"],"priority":1.6,"movespeed":0.052,
             "seekingRange":20,"animation":"Run","whenInEmotionState":"fleeondamage"},
            {"code":"seekentity","entityCodes":["player"],"priority":1.5,"movespeed":0.045,
             "seekingRange":15,"belowTempSeekingRange":25,"belowTempThreshold":-5,
             "animation":"Run","animationSpeed":2,"leapAtTarget":true,"leapChance":0.01},
            {"code":"wander","movespeed":0.025,"animation":"formal-walk","priority":0.5},
            {"code":"idle","priority":0.4}
        ]}
        """);
    private static readonly JsonObject BearCombat = JsonObject.FromJson("""
        {"code":"taskai","aiCreatureType":"LandCreature","aitasks":[
            {"code":"meleeattack","entityCodes":["player"],"priority":2,"damage":12,"damageTier":2,
             "damageType":"SlashingAttack","slot":1,"minDist":2,"minVerDist":1.5,
             "mincooldown":1500,"maxcooldown":1500,"attackDurationMs":800,
             "damagePlayerAtMs":500,"animation":"Attack"},
            {"code":"seekentity","entityCodes":["player"],"priority":1.6,"movespeed":0.055,
             "extraTargetDistance":0.5,"seekingRange":16,"belowTempSeekingRange":20,
             "belowTempThreshold":-10,"animation":"Run","animationSpeed":2},
            {"code":"wander","movespeed":0.022,"animation":"formal-walk","priority":0.5},
            {"code":"idle","priority":0.4}
        ]}
        """);

    internal BrigandTraders()
    {
        patch.Patch(AccessTools.DeclaredMethod(typeof(EntityTrader), nameof(EntityTrader.Initialize)),
            prefix: new HarmonyMethod(typeof(BrigandTraders), nameof(Configure)));
        patch.Patch(AccessTools.DeclaredMethod(typeof(EntityTrader), nameof(EntityTrader.OnEntitySpawn)),
            postfix: new HarmonyMethod(typeof(BrigandTraders), nameof(Equip)));
        patch.Patch(AccessTools.DeclaredMethod(typeof(EntityBehaviorConversable), nameof(EntityBehaviorConversable.OnInteract)),
            prefix: new HarmonyMethod(typeof(BrigandTraders), nameof(AllowConversation)));
    }

    private static void Configure(EntityTrader __instance, ref EntityProperties __0, ICoreAPI __1)
    {
        if (!__instance.WatchedAttributes.HasAttribute(HideKey)) return;
        bool chief = __instance.WatchedAttributes.GetBool(ChiefKey);
        var properties = __0.Clone();
        if (chief)
        {
            properties.EyeHeight *= 1.15;
            properties.CollisionBoxSize.X *= 1.15f;
            properties.CollisionBoxSize.Y *= 1.15f;
            if (properties.Client != null) properties.Client.Size *= 1.15f;
        }
        // Preserve Trader rendering and loot. Change combat and equipment only for spawned brigands.
        if (properties.Server != null && __1.Side == EnumAppSide.Server)
            properties.Server.BehaviorsAsJsonObj = properties.Server.BehaviorsAsJsonObj
                .Select(config => config["code"].AsString() == "taskai" ? (chief ? BearCombat : WolfCombat).Clone() : config)
                .Concat(chief ? [Inventory.Clone()] : Array.Empty<JsonObject>()).ToArray();
        if (properties.Client != null && chief && __1.Side == EnumAppSide.Client)
            properties.Client.BehaviorsAsJsonObj = [.. properties.Client.BehaviorsAsJsonObj, Inventory.Clone()];
        __0 = properties;
    }

    private static void Equip(EntityTrader __instance)
    {
        string? hide = __instance.WatchedAttributes.GetString(HideKey);
        if (hide == null || __instance.World.Side != EnumAppSide.Server) return;
        var slots = __instance.OutfitSlots;
        var codes = __instance.OutfitCodes?.ToArray();
        int wrap = Array.IndexOf(slots ?? [], "shoulder");
        if (codes != null && wrap >= 0 && wrap < codes.Length)
        {
            codes[wrap] = $"retrotale-bearwrap-{hide}";
            __instance.OutfitCodes = codes;
        }

        if (!__instance.WatchedAttributes.GetBool(ChiefKey)) return;
        Set(__instance.RightHandItemSlot, "game:blade-blackguard-iron");
        Set(__instance.LeftHandItemSlot, "game:shield-woodmetal");
        void Set(ItemSlot? slot, string code)
        {
            if (slot == null || __instance.World.GetItem(new AssetLocation(code)) is not { } item)
                throw new InvalidOperationException($"Could not equip the Chieftain with {code}.");
            slot.Itemstack = new ItemStack(item);
            slot.MarkDirty();
        }
    }

    private static bool AllowConversation(Entity ___entity) => !___entity.WatchedAttributes.HasAttribute(HideKey);

    public void Dispose() => patch.UnpatchAll(patch.Id);
}
