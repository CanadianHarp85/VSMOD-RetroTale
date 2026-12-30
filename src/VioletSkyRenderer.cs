using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace RetroTale;

// Reuse the engine sky mesh for dimension-specific skies.
internal sealed class VioletSkyRenderer : IDisposable
{
    internal const string DimensionKey = "retrotaleVioletSkyDimension";
    internal const string VoidSkyKey = "retrotaleVoidSky";
    internal const string SkyModeKey = "retrotaleSkyMode";
    private readonly Harmony patch = new("retrotale.violet-sky");
    private readonly ICoreClientAPI api;
    private readonly ILogger logger;
    private const string AmbientKey = "retrotale-resolute";
    private readonly long ambientTick;
    private readonly AmbientModifier golden = Daylight([1f, .95f, .85f]);
    private readonly AmbientModifier teal = Daylight([.86f, .98f, 1f]);
    private readonly AmbientModifier sunset = Daylight([1f, .78f, .6f]);
    private IShaderProgram? shader;
    private bool failed;
    private static VioletSkyRenderer? active;

    internal VioletSkyRenderer(ICoreClientAPI api, ILogger logger)
    {
        this.api = api;
        this.logger = logger;
        ambientTick = api.Event.RegisterGameTickListener(_ => UpdateAmbient(), 100);
        var sky = AccessTools.TypeByName("Vintagestory.Client.NoObf.SystemRenderSkyColor");
        if (sky == null || AccessTools.Field(sky, "skyIcosahedron") == null ||
            AccessTools.DeclaredMethod(sky, "OnRenderFrame3D", [typeof(float)]) is not { } render)
        {
            logger.Warning("Violet Sky could not find the Vintage Story sky renderer.");
            return;
        }
        patch.Patch(render, prefix: new HarmonyMethod(typeof(VioletSkyRenderer), nameof(BeforeSky)));
        active = this;
    }

    private static bool BeforeSky(MeshRef? ___skyIcosahedron) =>
        active?.Draw(___skyIcosahedron) != true;

    private bool Draw(MeshRef? mesh)
    {
        var player = api.World?.Player?.Entity;
        if (failed || mesh == null || player == null ||
            player.WatchedAttributes.GetInt(DimensionKey, -1) != player.Pos.Dimension)
            return false;
        if (shader == null)
        {
            var program = api.Shader.NewShaderProgram();
            program.AssetDomain = "retrotale";
            api.Shader.RegisterFileShaderProgram("retrotalevioletsky", program);
            if (!program.Compile())
            {
                failed = true;
                logger.Warning("Violet Sky shader did not compile. Using the base sky renderer.");
                return false;
            }
            shader = program;
        }

        var render = api.Render;
        shader.Use();
        render.GLDisableDepthTest();
        try
        {
            shader.UniformMatrix("projectionMatrix", render.CurrentProjectionMatrix);
            shader.UniformMatrix("viewMatrix", render.CurrentModelviewMatrix);
            shader.Uniform("skyMode", player.WatchedAttributes.GetBool(RetroSystem.InstabilityKey)
                ? 4 : player.WatchedAttributes.GetInt(SkyModeKey));
            render.RenderMesh(mesh);
        }
        finally
        {
            shader.Stop();
            render.GLEnableDepthTest();
        }
        return true;
    }

    private static AmbientModifier Daylight(float[] tint)
    {
        var modifier = new AmbientModifier().EnsurePopulated();
        modifier.AmbientColor = new WeightedFloatArray(tint, 1);
        modifier.SceneBrightness = new WeightedFloat(1, 1);
        modifier.FogBrightness = new WeightedFloat(1, 1);
        return modifier;
    }

    private void UpdateAmbient()
    {
        var player = api.World?.Player?.Entity;
        int mode = player != null && player.WatchedAttributes.GetInt(DimensionKey, -1) == player.Pos.Dimension
            ? player.WatchedAttributes.GetInt(SkyModeKey)
            : 0;
        if (mode is 2 or 3 && player!.WatchedAttributes.GetBool(RetroSystem.InstabilityKey))
            api.World?.AddCameraShake(.85f);
        if (mode is 2 or 3 or VulcanSunset.SkyMode) api.Ambient.CurrentModifiers[AmbientKey] = mode == 2 ? golden : mode == 3 ? teal : sunset;
        else api.Ambient.CurrentModifiers.Remove(AmbientKey);
    }

    public void Dispose()
    {
        if (active == this) active = null;
        patch.UnpatchAll(patch.Id);
        shader?.Dispose();
        api.Event.UnregisterGameTickListener(ambientTick);
        api.Ambient.CurrentModifiers.Remove(AmbientKey);
    }
}
