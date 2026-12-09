using System.Runtime.CompilerServices;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;

namespace RetroTale;

internal sealed class ResoluteGlow : IDisposable
{
    internal const string UntilKey = "retrotale-resolute-glow-until";
    internal const long AfterVisitMilliseconds = 600_000;
    private static readonly byte[] RespawnLight = [33, 7, 10];
    private const int RespawnModelGlow = 200;
    private static readonly ConditionalWeakTable<EntityPlayer, ModelGlow> ModelGlows = new();
    private readonly Harmony harmony = new("retrotale.resolute-glow");

    private sealed class ModelGlow(int original)
    {
        internal readonly int Original = original;
    }

    internal ResoluteGlow() => harmony.Patch(
        AccessTools.DeclaredPropertyGetter(typeof(EntityPlayer), nameof(EntityPlayer.LightHsv)),
        prefix: new HarmonyMethod(typeof(ResoluteGlow), nameof(BeforeLight)),
        postfix: new HarmonyMethod(typeof(ResoluteGlow), nameof(AfterLight)));

    private static void BeforeLight(EntityPlayer __instance)
    {
        if (ModelGlows.TryGetValue(__instance, out var state))
        {
            if (__instance.Properties?.Client is { } client &&
                client.GlowLevel == RespawnModelGlow) client.GlowLevel = state.Original;
            ModelGlows.Remove(__instance);
        }
    }

    private static void AfterLight(EntityPlayer __instance, ref byte[]? __result)
    {
        if (!__instance.Alive || __instance.Player?.WorldData.CurrentGameMode == EnumGameMode.Spectator ||
            __instance.WatchedAttributes.GetLong(UntilKey) <= RetroSystem.Now) return;

        if (__result == null || __result[2] < RespawnLight[2]) __result = RespawnLight;
        if (__instance.World.Side != EnumAppSide.Client || __instance.Properties?.Client is not { } client ||
            client.GlowLevel >= RespawnModelGlow) return;
        ModelGlows.Add(__instance, new ModelGlow(client.GlowLevel));
        client.GlowLevel = RespawnModelGlow;
    }

    public void Dispose() => harmony.UnpatchAll(harmony.Id);
}
