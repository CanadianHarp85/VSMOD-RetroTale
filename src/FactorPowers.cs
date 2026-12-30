using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;

namespace RetroTale;

/// <summary>
/// Activated powers of RetroTale's own Factors. A Factor works in the hand by holding right-click. Socketed into a
/// Hephaestus Technique weapon it works by holding Ctrl and right-click, and a Huskblade doubles it and removes the wait.
/// </summary>
public sealed class FactorPowers : ModSystem
{
    internal const string IdKey = "hephtechFactor";
    private sealed class Use
    {
        internal bool Held;
        internal long ReadyAt;
        internal long EndsAt;
    }

    private readonly Dictionary<string, Use> uses = new(StringComparer.Ordinal);
    private Soulsuck soulsuck = null!;
    private ICoreServerAPI server = null!;

    public override void StartServerSide(ICoreServerAPI api)
    {
        server = api;
        soulsuck = api.ModLoader.GetModSystem<Soulsuck>();
        api.Event.RegisterGameTickListener(_ => Tick(), 100);
        api.Event.PlayerLeave += player => uses.Remove(player.PlayerUID);
    }

    private static string? Id(ItemStack? stack) => stack?.Collectible?.Attributes?[IdKey].AsString();

    /// <summary>The Factor in a hand-held stack: the item itself, or the one socketed into a weapon.</summary>
    internal static (string? Id, bool Socketed, bool Husk) Find(ItemStack? stack, IWorldAccessor world)
    {
        if (stack?.Collectible == null) return default;
        if (Id(stack) is { } own) return (own, false, false);
        if (stack.Attributes.GetTreeAttribute("hephtech-fittings")?.GetItemstack("factor") is not { } fitted ||
            !fitted.ResolveBlockOrItem(world)) return default;
        bool husk = stack.Collectible.Code is { Domain: "hephtech", Path: "blade-huskblade-steel" } ||
            stack.Collectible.Attributes?["hephtechHuskblade"].AsBool() == true;
        return (Id(fitted), true, husk);
    }

    /// <summary>Each Factor in the Terror line reaches 2 blocks further than the last, starting at 10 on a Huskblade.</summary>
    internal static float TerrorRadius(string? id, bool husk)
    {
        int tier = Array.IndexOf(["terror", "terrorer", "terrorist", "fearmonger"], id);
        return tier < 0 ? 0 : (husk ? 10 : 5) + tier * 2;
    }

    private void Tick()
    {
        foreach (var player in server.World.AllOnlinePlayers)
            if (player.Entity is { } entity) Step(entity, player.PlayerUID, player.InventoryManager.ActiveHotbarSlot?.Itemstack);
    }

    internal void Step(EntityPlayer player, string uid, ItemStack? hand)
    {
        var (id, socketed, husk) = Find(hand, server.World);
        float radius = TerrorRadius(id, husk);
        bool held = (radius > 0 || id == "crystalline") && player.Alive && player.Controls.RightMouseDown && (!socketed || player.Controls.CtrlKey);
        if (!uses.TryGetValue(uid, out var use))
        {
            if (!held) return;
            uses[uid] = use = new Use();
        }
        long now = server.World.ElapsedMilliseconds;
        bool pressed = held && !use.Held;
        use.Held = held;
        if (id == "crystalline")
        {
            soulsuck.Set(player, 0);
            if (!pressed || now < use.ReadyAt || !player.OnGround || CrystalGrowth.Line(player, 6) == 0) return;
            // A Huskblade can use it again as soon as the last line has crumbled.
            use.ReadyAt = now + (husk ? 4000 : 10000);
            return;
        }
        if (husk && held)
        {
            if (pressed) Sound(player);
            use.EndsAt = now + 150;
        }
        else if (pressed && now >= use.ReadyAt)
        {
            Sound(player);
            use.EndsAt = now + 3000;
            use.ReadyAt = now + 10000;
        }
        // Letting go or putting the Factor away ends it early.
        soulsuck.Set(player, held && now < use.EndsAt ? radius : 0);
    }

    private void Sound(Entity player) =>
        server.World.PlaySoundAt(new AssetLocation("game:sounds/effect/tempstab-drain"), player, null, false, 24, .6f);
}
