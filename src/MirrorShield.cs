using System.Text;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace RetroTale;

/// <summary>Silver and titanium, melted together. Several ingots can be hammered into one work piece, as with the game's own metals.</summary>
public sealed class SilverTitanium : ItemIngot, IAnvilWorkable
{
    // The game's ingots look for their work item among its own metals.
    public new ItemStack? TryPlaceOn(ItemStack stack, BlockEntityAnvil anvil)
    {
        if (!CanWork(stack)) return null;
        if (anvil.WorkItemStack == null) CreateVoxelsFromIngot(api, ref anvil.Voxels);
        else if (anvil.WorkItemStack.Collectible.Variant["metal"] != Variant["metal"])
        {
            (api as Vintagestory.API.Client.ICoreClientAPI)?.TriggerIngameError(this, "notequal", Lang.Get("Must be the same metal to add voxels"));
            return null;
        }
        else if (AddVoxelsFromIngot(ref anvil.Voxels) == 0)
        {
            (api as Vintagestory.API.Client.ICoreClientAPI)?.TriggerIngameError(this, "requireshammering", Lang.Get("Try hammering down before adding additional voxels"));
            return null;
        }
        var work = new ItemStack(api.World.GetItem(new AssetLocation("retrotale", $"workitem-{Variant["metal"]}")));
        work.Collectible.SetTemperature(api.World, work, stack.Collectible.GetTemperature(api.World, stack));
        return work;
    }
}

/// <summary>
/// The Mirror Shield. Numbers by the user (2026-12-30): while it is raised, each hit has a 70% chance to hurt the attacker too, with 90% of lightning and fire,
/// 10% of melee and 5% of thrown damage. The holder still takes the hit as with any other shield.
/// </summary>
public sealed class MirrorShield : ItemShield
{
    private const double Chance = .7;
    private const float Elements = .9f, Melee = .1f, Thrown = .05f;

    public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
    {
        base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
        dsc.AppendLine(Lang.Get("retrotale:mirrorshield-info", Percent(Chance), Percent(Elements), Percent(Melee), Percent(Thrown)));
        static int Percent(double share) => (int)Math.Round(share * 100);
    }

    /// <summary>How much of a hit goes back. Lightning and fire count first, even when something thrown carried them.</summary>
    private static float Share(DamageSource source) => source.Type switch
    {
        EnumDamageType.Electricity or EnumDamageType.Fire or EnumDamageType.Lava => Elements,
        _ when source.SourceEntity is IProjectile => Thrown,
        EnumDamageType.BluntAttack or EnumDamageType.SlashingAttack or EnumDamageType.PiercingAttack or EnumDamageType.Tearing => Melee,
        _ => 0
    };

    internal static void BeforeDamage(Entity __instance, DamageSource __0, float __1, out float __state)
    {
        __state = 0;
        // Damage that a shield sent back can't bounce again, or two holders would never stop.
        if (__0 is null or Reflection || __1 <= 0 || __instance is not EntityPlayer { Alive: true } holder || holder.World.Side != EnumAppSide.Server ||
            holder.LeftHandItemSlot?.Itemstack?.Collectible is not MirrorShield && holder.RightHandItemSlot?.Itemstack?.Collectible is not MirrorShield ||
            !Raised(holder) || Attacker(__0) is not { Alive: true } attacker || attacker == holder ||
            holder.IsActivityRunning("invulnerable") && !__0.IgnoreInvFrames || !holder.ShouldReceiveDamage(__0, __1)) return;
        float share = Share(__0);
        // The full strength of the attack counts, before armor or the shield itself take something off.
        if (share > 0 && holder.World.Rand.NextDouble() < Chance) __state = __1 * share;
    }

    // The same test the game uses for a shield that is actively blocking.
    private static bool Raised(EntityPlayer holder) => holder.Controls.Sneak && holder.Attributes.GetInt("aiming") != 1;

    private static Entity? Attacker(DamageSource source) =>
        source.CauseEntity ?? (source.SourceEntity is IProjectile thrown ? thrown.FiredBy : source.SourceEntity);

    internal static void AfterDamage(Entity __instance, DamageSource __0, float __state)
    {
        if (__state <= 0 || __instance is not EntityPlayer holder || Attacker(__0) is not { Alive: true } attacker) return;
        attacker.ReceiveDamage(new Reflection
        {
            Source = EnumDamageSource.Player, SourceEntity = holder, CauseEntity = holder, Type = __0.Type, DamageTier = __0.DamageTier,
            IgnoreInvFrames = true, KnockbackStrength = 0
        }, __state);
        var world = holder.World;
        world.PlaySoundAt(new AssetLocation("game:sounds/effect/latch"), holder, null, true, 24);
        var at = holder.Pos.XYZ.Add(0, holder.LocalEyePos.Y * .75, 0);
        world.SpawnParticles(new SimpleParticleProperties(8, 12, ColorUtil.ToRgba(220, 215, 240, 255), at.AddCopy(-.4, -.3, -.4), at.AddCopy(.4, .3, .4),
            new Vec3f(-1.5f, -.3f, -1.5f), new Vec3f(1.5f, 1.2f, 1.5f), .35f, .1f, .12f, .3f, EnumParticleModel.Quad) { VertexFlags = 160 });
        (holder.Player as IServerPlayer)?.SendMessage(GlobalConstants.DamageLogChatGroup,
            Lang.Get("retrotale:mirrorshield-reflected", __state, attacker.GetName()), EnumChatType.Notification);
    }

    private sealed class Reflection : DamageSource;
}

public sealed class MirrorShieldSystem : ModSystem
{
    private readonly Harmony harmony = new("retrotale.mirror-shield");

    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Server;

    public override void StartServerSide(ICoreServerAPI api) =>
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Entity), nameof(Entity.ReceiveDamage)),
            prefix: new HarmonyMethod(typeof(MirrorShield), nameof(MirrorShield.BeforeDamage)),
            postfix: new HarmonyMethod(typeof(MirrorShield), nameof(MirrorShield.AfterDamage)));

    public override void Dispose() => harmony.UnpatchAll(harmony.Id);
}
