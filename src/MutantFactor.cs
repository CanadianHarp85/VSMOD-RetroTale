using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;

namespace RetroTale;

/// <summary>Shows how far a Mutant Factor has come.</summary>
public sealed class ItemMutantFactor : Item
{
    public override void GetHeldItemInfo(ItemSlot slot, StringBuilder text, IWorldAccessor world, bool debug)
    {
        base.GetHeldItemInfo(slot, text, world, debug);
        text.AppendLine(Lang.Get("retrotale:mutant-factor-progress", slot.Itemstack?.Attributes.GetInt(MutantFactors.KillsKey) ?? 0));
    }
}

/// <summary>
/// A Mutant Factor watches its owner kill, in the hand or in a weapon. After 6 to 14 kills it settles into another Factor.
/// </summary>
public sealed class MutantFactors : ModSystem
{
    internal const string Kind = "mutant", KillsKey = "retrotale-mutant-kills", NeedKey = "retrotale-mutant-need";
    // The top of the Terror line has to be crafted.
    private static readonly HashSet<string> Never = new(StringComparer.Ordinal) { Kind, "terrorist", "fearmonger" };
    private ICoreServerAPI api = null!;
    private Item[] outcomes = [];

    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Server;

    public override void StartServerSide(ICoreServerAPI sapi)
    {
        api = sapi;
        api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, () => outcomes = api.World.Items.Where(item => item?.Code != null &&
            item.Attributes?[FactorPowers.IdKey].AsString() is { Length: > 0 } id && !Never.Contains(id)).ToArray());
        api.Event.OnEntityDeath += Count;
    }

    public override void Dispose()
    {
        if (api != null) api.Event.OnEntityDeath -= Count;
    }

    private void Count(Entity victim, DamageSource? damage)
    {
        if (victim is not EntityAgent || victim is EntityPlayer || damage?.GetCauseEntity() is not EntityPlayer { Player: { } player } ||
            player.InventoryManager?.ActiveHotbarSlot is not { Empty: false } slot) return;
        if (Feed(slot.Itemstack) is not { } result) return;
        slot.Itemstack = result.Stack;
        slot.MarkDirty();
        if (result.Became is not { } factor) return;
        api.World.PlaySoundAt(new AssetLocation("game:sounds/effect/tempstab-drain"), player.Entity, null, true, 16, .8f);
        (player as IServerPlayer)?.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(((IServerPlayer)player).LanguageCode, "retrotale:mutant-factor-settled", factor.GetName()), EnumChatType.Notification);
    }

    /// <summary>Adds one kill to a Mutant Factor held on its own or socketed in a weapon. Returns null when there is none.</summary>
    internal (ItemStack Stack, ItemStack? Became)? Feed(ItemStack held)
    {
        if (IsMutant(held))
        {
            var became = Grow(held);
            return (became ?? held, became);
        }
        if (held.Attributes.GetTreeAttribute("hephtech-fittings") is not { } fittings || fittings.GetItemstack("factor") is not { } fitted ||
            !fitted.ResolveBlockOrItem(api.World) || !IsMutant(fitted)) return null;
        var settled = Grow(fitted);
        fittings.SetItemstack("factor", settled ?? fitted);
        return (held, settled);
    }

    private static bool IsMutant(ItemStack? stack) => stack?.Collectible?.Attributes?[FactorPowers.IdKey].AsString() == Kind;

    private ItemStack? Grow(ItemStack factor)
    {
        int need = factor.Attributes.GetInt(NeedKey);
        if (need <= 0) factor.Attributes.SetInt(NeedKey, need = api.World.Rand.Next(6, 15));
        int kills = factor.Attributes.GetInt(KillsKey) + 1;
        factor.Attributes.SetInt(KillsKey, kills);
        return kills < need || outcomes.Length == 0 ? null : new ItemStack(outcomes[api.World.Rand.Next(outcomes.Length)]);
    }
}
