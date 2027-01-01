using ProtoBuf;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace RetroTale;

[ProtoContract]
public sealed class AnvilStrikePacket
{
    [ProtoMember(1)] public int X { get; set; }
    [ProtoMember(2)] public int Y { get; set; }
    [ProtoMember(3)] public int Z { get; set; }
}

/// <summary>
/// The stand in the magma of The Ancient Forge. Once the magma around it has turned to stone and a whole anvil stands on it,
/// any hammer brings whoever strikes that anvil to the Vulcan Forge.
/// </summary>
public sealed class AncientAnvilStand : Block
{
    public override string GetPlacedBlockInfo(IWorldAccessor world, BlockPos pos, IPlayer forPlayer)
    {
        string text = base.GetPlacedBlockInfo(world, pos, forPlayer).TrimEnd();
        return (text.Length > 0 ? text + "\n" : "") + Lang.Get(Hot(world.BlockAccessor, pos) ? "retrotale:ancientanvil-hot" :
            world.BlockAccessor.GetBlock(pos.UpCopy()) is BlockAnvil ? "retrotale:ancientanvil-ready" : "retrotale:ancientanvil-empty");
    }

    /// <summary>Whether lava still touches the stand or the anvil on it, also at the corners.</summary>
    internal static bool Hot(IBlockAccessor blocks, BlockPos stand)
    {
        var at = stand.Copy();
        for (int x = -1; x <= 1; x++)
        for (int y = -1; y <= 1; y++)
        for (int z = -1; z <= 1; z++)
            if (blocks.GetBlock(at.Set(stand.X + x, stand.Y + y, stand.Z + z), BlockLayersAccess.Fluid).BlockMaterial == EnumBlockMaterial.Lava) return true;
        return false;
    }
}

/// <summary>
/// Looks after a ruin from its anvil stand: it lets the guard in once, and it turns the magma to stone where water reaches it. The game's own water only lies on top of lava, and hardens it just from the side.
/// </summary>
public sealed class AncientAnvilStandEntity : BlockEntity
{
    private const int Reach = 5, Depth = 3;
    /// <summary>Waits on the floor of the house above for the first visitor. Null leaves every ruin without a guard.</summary>
    private const string? Guard = "game:locust-corrupt-sawblade";
    private const int GuardHeight = 9, GuardReach = 3, GuardRange = 48;
    private bool cooling, guarded;

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        tree.SetBool("cooling", cooling);
        tree.SetInt("guard", guarded ? 1 : 0);
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor world)
    {
        base.FromTreeAttributes(tree, world);
        cooling = tree.GetBool("cooling");
        guarded = tree.GetInt("guard") == 1;
    }

    public override void Initialize(ICoreAPI api)
    {
        base.Initialize(api);
        if (api.Side == EnumAppSide.Server) RegisterGameTickListener(_ => { Cool(); if (guarded) PostGuard(); }, 700);
    }

    /// <summary>Only the schematics say that there is a guard to come, so a stand that someone places has none, and a slain guard stays away.</summary>
    private void PostGuard()
    {
        if (Guard == null || Api.World.GetEntityType(new AssetLocation(Guard)) is not { } type) { guarded = false; MarkDirty(); return; }
        if (Api.World.NearestPlayer(Pos.X, Pos.InternalY, Pos.Z)?.Entity is not { } visitor || visitor.Pos.Dimension != Pos.dimension ||
            visitor.Pos.SquareDistanceTo(Pos.ToVec3d()) > GuardRange * GuardRange) return;

        var blocks = Api.World.BlockAccessor;
        List<BlockPos> free = [];
        for (int x = -GuardReach; x <= GuardReach; x++)
        for (int z = -GuardReach; z <= GuardReach; z++)
        {
            var spot = Pos.AddCopy(x, GuardHeight, z);
            if (blocks.GetBlock(spot).Id == 0 && blocks.GetBlock(spot.UpCopy()).Id == 0 && blocks.GetBlock(spot.DownCopy()) is { Id: not 0 } floor && floor.SideSolid[BlockFacing.UP.Index]) free.Add(spot);
        }
        if (free.Count == 0) return;
        var guard = Api.World.ClassRegistry.CreateEntity(type);
        guard.Pos.SetPos(free[Api.World.Rand.Next(free.Count)].ToVec3d().Add(.5, .01, .5));
        guard.Pos.Dimension = Pos.dimension;
        guard.Pos.Yaw = (float)Api.World.Rand.NextDouble() * GameMath.TWOPI;
        // The game would take it away fifteen minutes after everyone has left, and it doesn't come twice.
        guard.Attributes.SetInt("minsecondsToDespawn", int.MaxValue);
        Api.World.SpawnEntity(guard);
        guarded = false;
        MarkDirty();
    }

    private void Cool()
    {
        var blocks = Api.World.BlockAccessor;
        var at = Pos.Copy();
        Block Fluid(int x, int y, int z) => blocks.GetBlock(at.Set(Pos.X + x, Pos.Y + y, Pos.Z + z), BlockLayersAccess.Fluid);
        bool Lava(int x, int y, int z) => Fluid(x, y, z).BlockMaterial == EnumBlockMaterial.Lava;
        bool Water(int x, int y, int z) => Fluid(x, y, z).LiquidCode == "water";

        List<BlockPos> wet = [], edge = [];
        for (int x = -Reach; x <= Reach; x++)
        for (int y = -Depth; y <= 0; y++)
        for (int z = -Reach; z <= Reach; z++)
        {
            if (!Lava(x, y, z)) continue;
            if (Water(x, y + 1, z) || Water(x + 1, y, z) || Water(x - 1, y, z) || Water(x, y, z + 1) || Water(x, y, z - 1)) wet.Add(Pos.AddCopy(x, y, z));
            else if (y >= -1 && !(Lava(x + 1, y, z) && Lava(x - 1, y, z) && Lava(x, y, z + 1) && Lava(x, y, z - 1))) edge.Add(Pos.AddCopy(x, y, z));
        }
        // One bucket seldom covers the whole pit, and none can get under the stand. So once water has touched the magma, the rest of its surface follows from the edges.
        bool was = cooling;
        cooling = wet.Count > 0 || cooling && edge.Count > 0;
        if (cooling != was) MarkDirty();
        if (!cooling) return;
        if (wet.Count == 0) wet = edge;

        // A few at a time, so that the stone spreads over the magma.
        int some = Math.Max(3, wet.Count / 3);
        foreach (var pos in wet.OrderBy(_ => Api.World.Rand.Next()).Take(some))
        {
            var stone = Api.World.GetBlock(new AssetLocation(blocks.GetBlock(pos, BlockLayersAccess.Fluid).LiquidLevel == 7 ? "game:rock-obsidian" : "game:rock-basalt"));
            if (stone == null) return;
            blocks.SetBlock(0, pos, BlockLayersAccess.Fluid);
            blocks.SetBlock(stone.Id, pos);
            var top = new Vec3d(pos.X, pos.InternalY + 1, pos.Z);
            Api.World.SpawnParticles(new SimpleParticleProperties(12, 20, ColorUtil.ToRgba(100, 225, 225, 225), top, top.AddCopy(1, .5, 1),
                new Vec3f(-.25f, .2f, -.25f), new Vec3f(.25f, .8f, .25f), 2, -.03f, .3f, .9f, EnumParticleModel.Quad));
        }
        Api.World.PlaySoundAt(new AssetLocation("game:sounds/sizzle"), wet[0].X + .5, wet[0].InternalY + 1, wet[0].Z + .5, null, true, 24);
    }
}

/// <summary>
/// Notices hammer strikes on the anvil of The Ancient Forge. The game tells the server nothing about a strike on an empty anvil,
/// so the client reports it and the server checks everything itself.
/// </summary>
internal static class AncientAnvil
{
    private const int Delay = 900;
    private static readonly HashSet<string> leaving = [];

    internal static void StartClient(ICoreClientAPI api, IClientNetworkChannel channel) =>
        api.Input.InWorldAction += (EnumEntityAction action, bool on, ref EnumHandling _) =>
        {
            if (!on || action is not (EnumEntityAction.InWorldLeftMouseDown or EnumEntityAction.InWorldRightMouseDown)) return;
            var player = api.World.Player;
            if (player.CurrentBlockSelection?.Position is { } pos && Ready(api.World, player, pos)) channel.SendPacket(new AnvilStrikePacket { X = pos.X, Y = pos.InternalY, Z = pos.Z });
        };

    internal static void StartServer(ICoreServerAPI api, IServerNetworkChannel channel, VulcanForge forge, System.Func<int, bool> isDestination)
    {
        leaving.Clear();
        channel.SetMessageHandler<AnvilStrikePacket>((player, packet) =>
        {
            var pos = new BlockPos(0);
            pos.SetAndCorrectDimension(packet.X, packet.Y, packet.Z);
            Strike(api, forge, isDestination, player, pos);
        });
    }

    /// <summary>Whether a hammer in this player's hand meets an empty anvil on the stand. While there is work on the anvil it is only an anvil.</summary>
    private static bool Ready(IWorldAccessor world, IPlayer player, BlockPos pos)
    {
        var slot = player.InventoryManager.ActiveHotbarSlot;
        return slot?.Itemstack?.Collectible.GetTool(slot) == EnumTool.Hammer && world.BlockAccessor.GetBlock(pos) is BlockAnvil &&
            world.BlockAccessor.GetBlock(pos.DownCopy()) is AncientAnvilStand && world.BlockAccessor.GetBlockEntity(pos) is not BlockEntityAnvil { WorkItemStack: not null };
    }

    internal static bool Strike(ICoreServerAPI api, VulcanForge forge, System.Func<int, bool> isDestination, IServerPlayer player, BlockPos pos)
    {
        var entity = player.Entity;
        if (entity is not { Alive: true, Teleporting: false } || entity.Pos.Dimension != pos.dimension || entity.Pos.SquareDistanceTo(pos.ToVec3d().Add(.5, .5, .5)) > 64 ||
            !Ready(api.World, player, pos)) return false;
        string? refusal = AncientAnvilStand.Hot(api.World.BlockAccessor, pos.DownCopy()) ? "retrotale:ancientanvil-hot" : isDestination(pos.dimension) ? "retrotale:ancientanvil-refused" : null;
        if (refusal != null)
        {
            player.SendIngameError("retrotale-ancientanvil", Lang.GetL(player.LanguageCode, refusal));
            return false;
        }
        if (!leaving.Add(player.PlayerUID)) return false;
        var top = new Vec3d(pos.X + .5, pos.InternalY + .7, pos.Z + .5);
        api.World.PlaySoundAt(new AssetLocation("game:sounds/effect/anvilhit"), top.X, top.Y, top.Z, null, .6f, 32, 1);
        api.World.SpawnParticles(new SimpleParticleProperties(70, 90, ColorUtil.ToRgba(255, 255, 160, 50), top.AddCopy(-.3, 0, -.3), top.AddCopy(.3, .1, .3),
            new Vec3f(-2.5f, 1.5f, -2.5f), new Vec3f(2.5f, 5, 2.5f), 1.1f, .8f, .1f, .3f, EnumParticleModel.Cube) { VertexFlags = 220 });
        api.Event.RegisterCallback(_ =>
        {
            leaving.Remove(player.PlayerUID);
            if (player.ConnectionState == EnumClientState.Playing && player.Entity is { Alive: true, Teleporting: false } live && live.Pos.Dimension == pos.dimension)
                forge.Enter(player, forge.Unlocked ? "retrotale:vulcan-founded-anvil" : "retrotale:vulcan-arrival-anvil");
        }, Delay);
        return true;
    }
}
