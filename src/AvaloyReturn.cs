using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace RetroTale;

internal sealed class AvaloyReturn : IDisposable
{
    private readonly Harmony harmony = new("retrotale.avaloy-return");

    internal AvaloyReturn(ICoreServerAPI api) =>
        api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, () =>
        {
            var relics = api.ModLoader.GetModSystem("LostRelics.LostRelicsMod");
            var scroll = relics?.GetType().Assembly.GetType("LostRelics.ItemRelicScroll");
            if (scroll != null && AccessTools.DeclaredMethod(scroll, "Cast",
                [typeof(ICoreServerAPI), typeof(EntityPlayer), typeof(IServerPlayer), typeof(string), typeof(bool)])
                is { IsStatic: true } cast && cast.ReturnType == typeof(bool))
                harmony.Patch(cast, prefix: new HarmonyMethod(typeof(AvaloyReturn), nameof(BeforeCast)));
        });

    private static bool BeforeCast(ICoreServerAPI __0, EntityPlayer __1, IServerPlayer __2, string __3, ref bool __result)
    {
        if (__3 != "avaloy" || __2 == null) return true;
        var retro = __0.ModLoader.GetModSystem<RetroSystem>();
        if (!retro.IsDestination(__1.Pos.Dimension)) return true;

        __result = retro.TryAvaloyReturn(__2);
        if (!__result)
            __2.SendIngameError("retrotale-avaloy-return", "Avaloy could not start a return to the original Transplanar.");
        return false;
    }

    public void Dispose() => harmony.UnpatchAll(harmony.Id);
}
