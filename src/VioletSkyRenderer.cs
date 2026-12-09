using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace RetroTale;

// Replace the engine's background pass only in Violet, reusing its camera-centered sky mesh.
internal sealed class VioletSkyRenderer : IDisposable
{
    internal const string DimensionKey = "retrotaleVioletSkyDimension";
    internal const string VoidSkyKey = "retrotaleVoidSky";
    private readonly Harmony patch = new("retrotale.violet-sky");
    private readonly ICoreClientAPI api;
    private readonly ILogger logger;
    private IShaderProgram? shader;
    private bool failed;
    private static VioletSkyRenderer? active;

    internal VioletSkyRenderer(ICoreClientAPI api, ILogger logger)
    {
        this.api = api;
        this.logger = logger;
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
            shader.Uniform("voidSky", player.WatchedAttributes.GetBool(VoidSkyKey) ? 1 : 0);
            render.RenderMesh(mesh);
        }
        finally
        {
            shader.Stop();
            render.GLEnableDepthTest();
        }
        return true;
    }

    public void Dispose()
    {
        if (active == this) active = null;
        patch.UnpatchAll(patch.Id);
        shader?.Dispose();
    }
}
