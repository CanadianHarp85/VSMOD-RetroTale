using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace RetroTale;

// Vintage Story 1.22.7 can fault in GL.BindTexture when atlas mipmaps are built on a worker.
// Use the engine's existing main-thread branch without changing or saving client settings.
internal sealed class ClientAtlasWorkaround : IDisposable
{
    private readonly Harmony patch = new("retrotale.client-atlas-main-thread");

    public ClientAtlasWorkaround()
    {
        var startup = AccessTools.TypeByName("Vintagestory.Client.NoObf.ClientSystemStartup");
        var atlas = AccessTools.TypeByName("Vintagestory.Client.NoObf.TextureAtlasManager");
        if (startup == null || atlas == null)
            throw new MissingMemberException("Vintage Story client atlas types were not found.");
        var target = AccessTools.DeclaredMethod(startup, "FinaliseTextureAtlas", [atlas, typeof(string), typeof(Action)])
            ?? throw new MissingMethodException(startup.FullName, "FinaliseTextureAtlas");
        patch.Patch(target, transpiler: new HarmonyMethod(typeof(ClientAtlasWorkaround), nameof(UseMainThread)));
    }

    private static IEnumerable<CodeInstruction> UseMainThread(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var switches = Enumerable.Range(0, code.Count)
            .Where(i => code[i].opcode == OpCodes.Call &&
                code[i].operand is MethodInfo { Name: "get_OffThreadMipMapCreation", IsStatic: true } getter &&
                getter.DeclaringType?.FullName == "Vintagestory.Client.NoObf.ClientSettings" &&
                getter.ReturnType == typeof(bool) && getter.GetParameters().Length == 0).ToArray();
        if (switches.Length != 1 || switches[0] + 1 >= code.Count ||
            (code[switches[0] + 1].opcode != OpCodes.Brfalse && code[switches[0] + 1].opcode != OpCodes.Brfalse_S))
            throw new InvalidOperationException("The client atlas loading branch differs from the known implementation.");

        // Preserve incoming branch labels and exception boundaries while replacing the bool getter.
        code[switches[0]].opcode = OpCodes.Ldc_I4_0;
        code[switches[0]].operand = null;
        return code;
    }

    public void Dispose() => patch.UnpatchAll(patch.Id);
}
