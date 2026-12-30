using System.Reflection;
using RetroTale.Core;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace RetroTale;

/// Visitors thrown out of a Resolute disc are carried off by Stand Resolute's giant hand before the normal return runs.
/// Needs Stand Resolute 1.3.0. With an older one, or with its hand turned off, they return at once as before.
public sealed partial class RetroSystem
{
    private Func<IServerPlayer, bool>? greatHand;
    private readonly HashSet<string> toldAboutHand = [];

    private static Func<IServerPlayer, bool>? GreatHandLink(ICoreServerAPI server)
    {
        var system = server.ModLoader.Systems.FirstOrDefault(s =>
            s.GetType().Name == "HandCarrySystem" && s.Mod.Info.ModID == "standresolute");
        return system?.GetType().GetMethod("HoldForHand", BindingFlags.Instance | BindingFlags.Public, [typeof(IServerPlayer)])
            is { } hold && hold.ReturnType == typeof(bool) ? hold.CreateDelegate<Func<IServerPlayer, bool>>(system) : null;
    }

    /// True while the hand is still lifting the player. The hand keeps its grip until the player is in another
    /// dimension, so this is asked on every tick until then.
    private bool CarriedByHand(IServerPlayer player, ReturnReason reason)
    {
        if (greatHand == null || !ReturnVisit.ThrownOut(reason) || ResoluteDestination(player.Entity.Pos.Dimension) == null)
        {
            toldAboutHand.Remove(player.PlayerUID);
            return false;
        }
        bool carried = greatHand(player);
        if (carried && toldAboutHand.Add(player.PlayerUID)) Tell(player, Lang.Get("retrotale:notice-extraction"));
        return carried;
    }
}
