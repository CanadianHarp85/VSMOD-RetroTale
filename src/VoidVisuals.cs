using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.GameContent;

namespace RetroTale;

internal sealed class VoidVisuals : IDisposable
{
    private const string Uniform = "retroTaleVoidStrength";
    private readonly Harmony patch = new("retrotale.void-visuals");
    private readonly ICoreClientAPI api;
    private static ICoreClientAPI? active;

    internal VoidVisuals(ICoreClientAPI client)
    {
        api = client;
        active = client;
        var program = AccessTools.TypeByName("Vintagestory.Client.NoObf.ShaderProgram");
        var programBase = AccessTools.TypeByName("Vintagestory.Client.NoObf.ShaderProgramBase");
        if (AccessTools.DeclaredMethod(program, "Compile") is not { } compile ||
            AccessTools.DeclaredMethod(programBase, "Use") is not { } use)
            return;
        patch.Patch(compile, prefix: new HarmonyMethod(typeof(VoidVisuals), nameof(InjectColor)));
        patch.Patch(use, postfix: new HarmonyMethod(typeof(VoidVisuals), nameof(SetStrength)));
        api.Event.LevelFinalize += ReloadOnce;
    }

    private void ReloadOnce()
    {
        api.Event.LevelFinalize -= ReloadOnce;
        api.Shader.ReloadShaders();
    }

    private static void InjectColor(object __instance)
    {
        if (__instance is not IShaderProgram program || program.FragmentShader?.Code is not { } source ||
            source.Contains(Uniform, StringComparison.Ordinal)) return;
        const string uniform = "uniform float retroTaleVoidStrength;";
        if (program.PassName == "guigear" && source.Contains("vec3 tealDarkCol", StringComparison.Ordinal))
        {
            program.FragmentShader.Code = source.Replace("void main", uniform + "\nvoid main", StringComparison.Ordinal)
                .Replace("vec3 tealDarkCol",
                    "tealCol = mix(tealCol, vec3(0.41, 0.13, 0.70), retroTaleVoidStrength);\n\tvec3 tealDarkCol",
                    StringComparison.Ordinal);
        }
        else if (program.PassName == "final" && source.Contains("outColor.a=1;", StringComparison.Ordinal))
        {
            program.FragmentShader.Code = source.Replace("void main", uniform + "\nvoid main", StringComparison.Ordinal)
                .Replace("outColor.a=1;",
                    "outColor.rgb = mix(outColor.rgb, outColor.rgb * vec3(0.87, 0.54, 1.13) + vec3(0.032, 0.0, 0.052), retroTaleVoidStrength * 0.56);\n\toutColor.a=1;",
                    StringComparison.Ordinal);
        }
    }

    private static void SetStrength(object __instance)
    {
        if (__instance is not IShaderProgram program || program.PassName is not ("guigear" or "final") ||
            !program.HasUniform(Uniform)) return;
        var player = active?.World?.Player?.Entity;
        bool inside = player != null && player.WatchedAttributes.GetBool(VioletSkyRenderer.VoidSkyKey) &&
            player.WatchedAttributes.GetInt(VioletSkyRenderer.DimensionKey, -1) == player.Pos.Dimension;
        double stability = inside ? player!.GetBehavior<EntityBehaviorTemporalStabilityAffected>()?.OwnStability ?? 1 : 1;
        float strength = inside ? (float)(.2 + .8 * (1 - Math.Clamp(stability, 0, 1))) : 0;
        program.Uniform(Uniform, strength);
    }

    public void Dispose()
    {
        api.Event.LevelFinalize -= ReloadOnce;
        if (active == api) active = null;
        patch.UnpatchAll(patch.Id);
    }
}
