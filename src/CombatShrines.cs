using System.Text.Json;
using HarmonyLib;
using RetroTale.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace RetroTale;

public sealed class CombatShrines : ModSystem
{
    private const string SaveKey = "retrotale-shrine-gifts-v1";
    private readonly Harmony harmony = new("retrotale.combat-shrines");
    private Dictionary<string, ShrineGift> gifts = new(StringComparer.Ordinal);
    private ICoreServerAPI server = null!;
    private TagSetFast rust;
    private TagSetFast resolute;

    public override void Start(ICoreAPI api)
    {
        api.RegisterBlockClass("RetroTaleCombatShrine", typeof(CombatShrineBlock));
        api.RegisterBlockEntityClass("RetroTaleCombatShrine", typeof(CombatShrineEntity));
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        server = api;
        rust = api.EntityTagRegistry.CreateTagSet((IEnumerable<string>)["rust-creature"]);
        resolute = api.EntityTagRegistry.CreateTagSet((IEnumerable<string>)["resolute-creature"]);
        api.Event.SaveGameLoaded += () =>
        {
            if (api.WorldManager.SaveGame.GetData(SaveKey) is { } saved)
                gifts = JsonSerializer.Deserialize<Dictionary<string, ShrineGift>>(saved) ?? new(StringComparer.Ordinal);
        };
        api.Event.GameWorldSave += Save;
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Entity), nameof(Entity.ReceiveDamage)),
            prefix: new HarmonyMethod(typeof(CombatShrines), nameof(Boost)));
    }

    internal ShrineGift Get(string uid) => gifts.GetValueOrDefault(uid);

    internal void Grant(string uid, ShrineGift gift)
    {
        gifts[uid] = Get(uid) | gift;
        Save();
    }

    private void Save() => server.WorldManager.SaveGame.StoreData(SaveKey, JsonSerializer.SerializeToUtf8Bytes(gifts));

    private static void Boost(Entity __instance, DamageSource __0, ref float __1)
    {
        if (__instance is EntityPlayer || __instance.World.Side != EnumAppSide.Server || __1 <= 0 ||
            __0 == null || __0.Type == EnumDamageType.Heal) return;
        var projectile = __0.SourceEntity as IProjectile;
        EntityPlayer? attacker = projectile != null
            ? projectile.FiredBy as EntityPlayer
            : __0.GetCauseEntity() as EntityPlayer;
        if (attacker == null || attacker == __instance) return;
        var system = __instance.World.Api.ModLoader.GetModSystem<CombatShrines>();
        ShrineGift gift = system.Get(attacker.PlayerUID);
        if (gift == ShrineGift.None) return;
        bool melee = projectile == null && __0.Source == EnumDamageSource.Player &&
            __0.Type is EnumDamageType.BluntAttack or EnumDamageType.PiercingAttack or EnumDamageType.SlashingAttack or EnumDamageType.Tearing;
        var weapon = projectile?.ProjectileStack ?? (melee ? attacker.Player?.InventoryManager?.ActiveHotbarSlot?.Itemstack : null);
        var spear = weapon?.Collectible?.Code switch
        {
            { Domain: "stabilityspikes", Path: "spikespear-stable" } => ShrineSpear.Stability,
            { Domain: "stabilityspikes", Path: "spikespear-unstable" } => ShrineSpear.Instability,
            _ => ShrineSpear.None
        };
        __1 *= ShrineRules.Multiplier(gift, __instance.Properties.Tags.Overlaps(system.rust),
            __instance.Properties.Tags.Overlaps(system.resolute), spear);
    }

    public override void Dispose() => harmony.UnpatchAll(harmony.Id);
}

public sealed class CombatShrineBlock : Block
{
    internal bool IsCrafted => Code.Path.StartsWith("crafted-", StringComparison.Ordinal);
    internal ShrineGift Gift => Code.Path is "divinealtar" or "crafted-divinealtar" ? ShrineGift.Eternity : ShrineGift.Time;
    internal string Offering => Gift == ShrineGift.Eternity ? "game:gear-temporal" : "game:gear-rusty";
    internal string GiftName => Lang.Get(Gift == ShrineGift.Eternity ? "retrotale:gift-eternity" : "retrotale:gift-time");

    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer player, BlockSelection selection)
    {
        // Lost Relics' Tome of Rituals acts on the shrine itself.
        if (player.InventoryManager.ActiveHotbarSlot?.Itemstack?.Collectible.Code is { Domain: "lostrelics", Path: "book-thunderlord" }) return false;
        if (world.Side == EnumAppSide.Server && player is IServerPlayer server && selection?.Position is { } pos &&
            world.Claims.TryAccess(player, pos, EnumBlockAccessFlags.Use) &&
            world.BlockAccessor.GetBlockEntity(pos) is CombatShrineEntity shrine)
            shrine.Offer(server, this);
        return true;
    }

    public override void OnBlockBroken(IWorldAccessor world, BlockPos pos, IPlayer? byPlayer,
        float dropQuantityMultiplier = 1)
    {
        if (IsCrafted) base.OnBlockBroken(world, pos, byPlayer, dropQuantityMultiplier);
    }

    public override ItemStack[] GetDrops(IWorldAccessor world, BlockPos pos, IPlayer? byPlayer,
        float dropQuantityMultiplier = 1)
    {
        if (!IsCrafted) return [];
        var drop = new ItemStack(this);
        if (world.BlockAccessor.GetBlockEntity(pos) is CombatShrineEntity shrine)
            drop.Attributes.SetLong(CombatShrineEntity.ReadyAtAttribute, shrine.ReadyAt);
        return [drop];
    }

    public override void OnBlockExploded(IWorldAccessor world, BlockPos pos, BlockPos center,
        EnumBlastType blastType, string? blastSource = null)
    {
        if (IsCrafted) base.OnBlockExploded(world, pos, center, blastType, blastSource);
    }
}

public sealed class CombatShrineEntity : BlockEntity
{
    internal const string ClassName = "RetroTaleCombatShrine";
    internal const string ReadyAtAttribute = "readyAtUnixMs";
    private const long CraftedCooldownMs = 24 * 60 * 60 * 1000;
    private long readyAt;
    internal long ReadyAt => readyAt;

    public override void OnBlockPlaced(ItemStack? byItemStack = null)
    {
        base.OnBlockPlaced(byItemStack);
        if (Block is CombatShrineBlock { IsCrafted: true })
            readyAt = byItemStack?.Attributes.GetLong(ReadyAtAttribute) ?? 0;
    }

    internal void Offer(IServerPlayer player, CombatShrineBlock shrine)
    {
        var slot = player.InventoryManager.ActiveHotbarSlot;
        var system = Api.ModLoader.GetModSystem<CombatShrines>();
        long now = RetroSystem.Now;
        var result = ShrineRules.Check(system.Get(player.PlayerUID), shrine.Gift,
            slot.Itemstack?.Collectible.Code.ToString() == shrine.Offering, readyAt, now);
        string message = result switch
        {
            ShrineRefusal.AlreadyGranted => Lang.Get("retrotale:shrine-owned", shrine.GiftName),
            ShrineRefusal.CoolingDown => Lang.Get("retrotale:shrine-wait", VisitCountdown.Display(readyAt - now)),
            ShrineRefusal.WrongOffering => Lang.Get(shrine.Gift == ShrineGift.Eternity ?
                "retrotale:shrine-offer-temporal" : "retrotale:shrine-offer-rusty"),
            _ => Lang.Get("retrotale:shrine-granted", shrine.GiftName)
        };
        if (result == ShrineRefusal.None)
        {
            if (slot.TakeOut(1) == null) return;
            readyAt = now + (shrine.IsCrafted ? CraftedCooldownMs : ShrineRules.CooldownMs);
            system.Grant(player.PlayerUID, shrine.Gift);
            slot.MarkDirty();
            MarkDirty(true);
        }
        player.SendMessage(GlobalConstants.GeneralChatGroup, message, EnumChatType.Notification);
    }

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        tree.SetLong(ReadyAtAttribute, readyAt);
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor world)
    {
        base.FromTreeAttributes(tree, world);
        readyAt = tree.GetLong(ReadyAtAttribute);
    }
}
