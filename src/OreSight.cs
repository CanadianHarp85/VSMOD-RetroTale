using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.Client.NoObf;
using Vintagestory.GameContent;

namespace RetroTale;

/// <summary>Dirty Slime. It costs health and stability, and for a while the eater sees ore through solid rock.</summary>
public sealed class DirtySlime : Item
{
    protected override void tryEatStop(float secondsUsed, ItemSlot slot, EntityAgent byEntity)
    {
        int before = slot.StackSize;
        base.tryEatStop(secondsUsed, slot, byEntity);
        if (api.Side != EnumAppSide.Server || slot.StackSize >= before) return;
        if (byEntity.GetBehavior<EntityBehaviorTemporalStabilityAffected>() is { } mind)
            mind.OwnStability = Math.Max(0, mind.OwnStability - .25);
        byEntity.WatchedAttributes.SetInt(OreSight.Key, byEntity.WatchedAttributes.GetInt(OreSight.Key) + 1);
    }
}

/// <summary>Draws an outline around every ore block within reach of a player who ate Dirty Slime, with nothing hiding it.</summary>
public sealed class OreSight : ModSystem, IRenderer
{
    internal const string Key = "retrotale-oresight";
    private const int Radius = 15, Most = 400;
    private const float Seconds = 45;
    private static readonly Dictionary<string, Vec4f> Colors = new()
    {
        ["nativecopper"] = new(1, .5f, .25f, 1), ["malachite"] = new(.2f, .85f, .5f, 1), ["cassiterite"] = new(.75f, .7f, .6f, 1),
        ["nativegold"] = new(1, .84f, .2f, 1), ["nativesilver"] = new(.85f, .92f, 1, 1), ["galena"] = new(.55f, .6f, .75f, 1),
        ["hematite"] = new(.8f, .25f, .2f, 1), ["limonite"] = new(.85f, .6f, .2f, 1), ["magnetite"] = new(.45f, .45f, .55f, 1),
        ["bituminouscoal"] = new(.3f, .3f, .35f, 1), ["lignite"] = new(.4f, .3f, .22f, 1), ["anthracite"] = new(.2f, .2f, .28f, 1),
        ["cinnabar"] = new(1, .1f, .15f, 1), ["sulfur"] = new(1, 1, .3f, 1), ["lapislazuli"] = new(.2f, .35f, 1, 1), ["emerald"] = new(.1f, 1, .35f, 1),
        ["diamond"] = new(.6f, 1, 1, 1), ["uranium"] = new(.5f, 1, .2f, 1), ["bismuthinite"] = new(.8f, .55f, .9f, 1), ["sphalerite"] = new(.7f, .5f, .35f, 1)
    };
    private static readonly Vec4f Plain = new(.95f, .95f, .95f, 1);
    private ICoreClientAPI capi = null!;
    private WireframeCube? cube;
    private readonly Matrixf matrix = new();
    private List<(BlockPos Pos, Vec4f Color)> found = [];
    private int seen = -1;
    private float left;
    private float scan;

    public double RenderOrder => .95;
    public int RenderRange => 32;
    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Client;

    public override void StartClientSide(ICoreClientAPI api)
    {
        capi = api;
        api.Event.RegisterRenderer(this, EnumRenderStage.AfterFinalComposition, "retrotale-oresight");
        api.Event.LeaveWorld += () => cube?.Dispose();
    }

    public void OnRenderFrame(float dt, EnumRenderStage stage)
    {
        if (capi.World.Player?.Entity is not { } me) return;
        int eaten = me.WatchedAttributes.GetInt(Key);
        if (seen < 0) seen = eaten;
        if (eaten != seen)
        {
            seen = eaten;
            left = Seconds;
            scan = 0;
        }
        if (left <= 0) return;
        if (!capi.IsGamePaused) left -= dt;
        scan -= dt;
        if (scan <= 0)
        {
            scan = 1.5f;
            Scan(me.Pos.AsBlockPos);
        }
        if (found.Count == 0) return;
        cube ??= WireframeCube.CreateUnitCube(capi, -1);
        var render = capi.Render;
        var program = capi.Shader.GetProgram((int)EnumShaderProgram.Wireframe);
        program.Use();
        render.LineWidth = 2;
        render.GLDisableDepthTest();
        render.GLDepthMask(false);
        render.GlToggleBlend(true);
        program.Uniform("origin", 0f, 0f, 0f);
        program.UniformMatrix("projectionMatrix", render.CurrentProjectionMatrix);
        float fade = Math.Min(1, left / 4);
        foreach (var (pos, color) in found)
        {
            matrix.Set(render.CameraMatrixOrigin).Translate(pos.X - me.CameraPos.X, pos.InternalY - me.CameraPos.Y, pos.Z - me.CameraPos.Z);
            program.UniformMatrix("modelViewMatrix", matrix.Values);
            program.Uniform("colorIn", new Vec4f(color.R, color.G, color.B, fade));
            render.RenderMesh(cube.modelRef);
        }
        program.Stop();
        render.LineWidth = 1.6f;
        render.GLEnableDepthTest();
        render.GLDepthMask(true);
    }

    private void Scan(BlockPos middle)
    {
        var next = new List<(BlockPos Pos, Vec4f Color)>();
        capi.World.BlockAccessor.WalkBlocks(middle.AddCopy(-Radius, -Radius, -Radius), middle.AddCopy(Radius, Radius, Radius), (block, x, y, z) =>
        {
            if (block.Id == 0 || block.FirstCodePart() != "ore" || middle.DistanceTo(x, y, z) > Radius) return;
            string path = block.Code.Path;
            next.Add((new BlockPos(x, y, z, middle.dimension), Colors.FirstOrDefault(pair => path.Contains(pair.Key)).Value ?? Plain));
        });
        if (next.Count > Most) next = next.OrderBy(ore => ore.Pos.DistanceSqTo(middle.X, middle.Y, middle.Z)).Take(Most).ToList();
        found = next;
    }

    void IDisposable.Dispose() { }
}
