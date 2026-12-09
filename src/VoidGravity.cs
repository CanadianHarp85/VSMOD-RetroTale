using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;

namespace RetroTale;

internal sealed class VoidGravity : IDisposable
{
    private readonly Harmony patch;
    private readonly EnumAppSide side;
    private static System.Func<int, bool>? serverDimension;
    private static ICoreClientAPI? client;

    internal VoidGravity(ICoreAPI api, System.Func<int, bool> isVoid)
    {
        side = api.Side;
        // Client and integrated server can coexist in one process.
        patch = new Harmony($"retrotale.void-gravity.{side}");
        bool alreadyPatched = client != null || serverDimension != null;
        if (side == EnumAppSide.Client) client = (ICoreClientAPI)api;
        else serverDimension = isVoid;
        if (alreadyPatched) return;
        var controlled = AccessTools.TypeByName("PModuleGravity");
        patch.Patch(AccessTools.DeclaredMethod(controlled, "DoApply"),
            transpiler: new HarmonyMethod(typeof(VoidGravity), nameof(ScaleAcceleration)));
        patch.Patch(AccessTools.DeclaredMethod(typeof(EntityBehaviorPassivePhysics), "MotionAndCollision"),
            transpiler: new HarmonyMethod(typeof(VoidGravity), nameof(ScaleAcceleration)));
    }

    private static double Scale(double gravity, Entity entity)
    {
        int dimension = entity.Pos.Dimension;
        bool inVoid = entity.World.Side == EnumAppSide.Server
            ? serverDimension?.Invoke(dimension) == true
            : client?.World?.Player?.Entity is { } player &&
                player.WatchedAttributes.GetInt(VioletSkyRenderer.DimensionKey, -1) == dimension &&
                player.WatchedAttributes.GetBool(VioletSkyRenderer.VoidSkyKey);
        return inVoid ? gravity * .5 : gravity;
    }

    private static IEnumerable<CodeInstruction> ScaleAcceleration(IEnumerable<CodeInstruction> instructions,
        MethodBase original)
    {
        bool passive = original.DeclaringType == typeof(EntityBehaviorPassivePhysics);
        var field = AccessTools.Field(original.DeclaringType, passive ? "GravityPerSecond" : "gravityPerSecond");
        int replacements = 0;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (!instruction.LoadsField(field)) continue;
            replacements++;
            yield return new CodeInstruction(passive ? OpCodes.Ldarg_0 : OpCodes.Ldarg_2);
            if (passive)
                yield return new CodeInstruction(OpCodes.Call,
                    AccessTools.PropertyGetter(typeof(EntityBehaviorPassivePhysics), nameof(EntityBehaviorPassivePhysics.Entity)));
            yield return new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(VoidGravity), nameof(Scale)));
        }
        if (replacements != 1)
            throw new InvalidOperationException($"Unable to identify the gravity acceleration in {original}.");
    }

    public void Dispose()
    {
        if (side == EnumAppSide.Client) client = null;
        else serverDimension = null;
        if (client == null && serverDimension == null)
        {
            patch.UnpatchAll("retrotale.void-gravity.Client");
            patch.UnpatchAll("retrotale.void-gravity.Server");
        }
    }
}
