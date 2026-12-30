using System.Text;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace RetroTale;

/// <summary>Rules shared by the fixtures of the Vulcan Forge. They only stand there, and nothing remains of them when they break.</summary>
internal static class VulcanFixture
{
    internal static bool Allows(IWorldAccessor world, BlockPos pos, IPlayer? player, ref string failure)
    {
        bool here = pos.dimension > 0 && (world.Side == EnumAppSide.Server
            ? world.Api.ModLoader.GetModSystem<RetroSystem>().Vulcan?.Holds(pos.dimension) == true
            : player?.Entity?.WatchedAttributes.GetInt(VulcanForge.InsideKey, -1) == pos.dimension);
        if (!here) failure = "retrotale-vulcanonly";
        return here;
    }
}

/// <summary>A red bloomery. It lights itself once it is full, and its contents can be taken out by hand.</summary>
public sealed class BlockVulcanBloomery : BlockBloomery
{
    private static readonly AssetLocation Chimney = new("retrotale", "vulcanbloomerychimney");

    public override bool TryPlaceBlock(IWorldAccessor world, IPlayer byPlayer, ItemStack itemstack, BlockSelection blockSel, ref string failureCode)
    {
        if (!VulcanFixture.Allows(world, blockSel.Position, byPlayer, ref failureCode) || !base.TryPlaceBlock(world, byPlayer, itemstack, blockSel, ref failureCode)) return false;
        var above = blockSel.Position.UpCopy();
        if (world.BlockAccessor.GetBlock(above).Id == 0) world.BlockAccessor.SetBlock(world.GetBlock(Chimney)!.Id, above);
        return true;
    }

    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
    {
        if (world.BlockAccessor.GetBlockEntity(blockSel.Position) is VulcanBloomery bloomery && bloomery.TryTake(byPlayer)) return true;
        return base.OnBlockInteractStart(world, byPlayer, blockSel);
    }

    public override ItemStack[] GetDrops(IWorldAccessor world, BlockPos pos, IPlayer byPlayer, float dropQuantityMultiplier = 1) => [];

    public override void OnBlockBroken(IWorldAccessor world, BlockPos pos, IPlayer byPlayer, float dropQuantityMultiplier = 1)
    {
        var above = pos.UpCopy();
        if (world.BlockAccessor.GetBlock(above).Code == Chimney) world.BlockAccessor.SetBlock(0, above);
        base.OnBlockBroken(world, pos, byPlayer, dropQuantityMultiplier);
    }

    public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
    {
        var help = base.GetPlacedBlockInteractionHelp(world, selection, forPlayer);
        return world.BlockAccessor.GetBlockEntity(selection.Position) is VulcanBloomery { Holding: true }
            ? [new WorldInteraction { ActionLangCode = "retrotale:blockhelp-vulcan-take", MouseButton = EnumMouseButton.Right, RequireFreeHand = true }, .. help] : help;
    }
}

public sealed class VulcanBloomery : BlockEntityBloomery
{
    private static readonly AccessTools.FieldRef<BlockEntityBloomery, InventoryGeneric> inventory =
        AccessTools.FieldRefAccess<BlockEntityBloomery, InventoryGeneric>("bloomeryInv");
    private InventoryGeneric Slots => inventory(this);
    internal bool Holding => !IsBurning && Slots.Any(slot => !slot.Empty);

    public override void Initialize(ICoreAPI api)
    {
        base.Initialize(api);
        if (api.Side == EnumAppSide.Server) RegisterGameTickListener(_ => Kindle(), 500);
    }

    /// <summary>Six lumps of fuel, and as much ore as they can smelt, set it alight.</summary>
    private void Kindle()
    {
        if (IsBurning || Slots[0].StackSize < 6 || Slots[1].Empty || !Slots[2].Empty || CanAdd(Slots[1].Itemstack)) return;
        if (TryIgnite()) Api.World.PlaySoundAt(new AssetLocation("game:sounds/environment/fire"), Pos, 0, null, true, 16, .6f);
    }

    /// <summary>An empty hand takes the finished metal first. Sneaking also takes back ore and fuel that isn't burning yet.</summary>
    internal bool TryTake(IPlayer player)
    {
        if (!player.InventoryManager.ActiveHotbarSlot.Empty || IsBurning) return false;
        int from = !Slots[2].Empty ? 2 : !player.Entity.Controls.ShiftKey ? -1 : !Slots[1].Empty ? 1 : !Slots[0].Empty ? 0 : -1;
        if (from < 0) return false;
        if (Api.Side == EnumAppSide.Client) return true;
        var stack = Slots[from].TakeOutWhole();
        player.InventoryManager.TryGiveItemstack(stack, true);
        // Glowing metal needs tongs in the other hand. Without them it lands on the floor, as it does at a forge.
        if (stack.StackSize > 0) Api.World.SpawnItemEntity(stack, Pos.ToVec3d().Add(.5, 1.2, .5));
        Api.World.PlaySoundAt(new AssetLocation("game:sounds/block/ingot"), Pos, 0, null);
        MarkDirty();
        return true;
    }

    public override void GetBlockInfo(IPlayer forPlayer, StringBuilder dsc)
    {
        base.GetBlockInfo(forPlayer, dsc);
        if (!Slots[2].Empty) dsc.AppendLine(Lang.Get("retrotale:vulcan-bloomery-done"));
        else if (!IsBurning) dsc.AppendLine(Lang.Get("retrotale:vulcan-bloomery-help"));
    }
}

public sealed class BlockVulcanChimney : Block
{
    public override bool TryPlaceBlock(IWorldAccessor world, IPlayer byPlayer, ItemStack itemstack, BlockSelection blockSel, ref string failureCode) =>
        VulcanFixture.Allows(world, blockSel.Position, byPlayer, ref failureCode) && base.TryPlaceBlock(world, byPlayer, itemstack, blockSel, ref failureCode);
    public override ItemStack[] GetDrops(IWorldAccessor world, BlockPos pos, IPlayer byPlayer, float dropQuantityMultiplier = 1) => [];
}

/// <summary>A furnace that never needs fuel and never cools.</summary>
public sealed class BlockMoltenFurnace : Block
{
    public override bool TryPlaceBlock(IWorldAccessor world, IPlayer byPlayer, ItemStack itemstack, BlockSelection blockSel, ref string failureCode) =>
        VulcanFixture.Allows(world, blockSel.Position, byPlayer, ref failureCode) && base.TryPlaceBlock(world, byPlayer, itemstack, blockSel, ref failureCode);

    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel) =>
        world.Claims.TryAccess(byPlayer, blockSel.Position, EnumBlockAccessFlags.Use) &&
        world.BlockAccessor.GetBlockEntity(blockSel.Position) is MoltenFurnace furnace && furnace.OnPlayerRightClick(byPlayer, blockSel);

    public override ItemStack[] GetDrops(IWorldAccessor world, BlockPos pos, IPlayer byPlayer, float dropQuantityMultiplier = 1) => [];
}

public sealed class MoltenFurnace : BlockEntityFirepit
{
    internal const int Heat = 1600;
    public override string DialogTitle => Lang.Get("retrotale:block-moltenfurnace");
    internal bool Untouched => inputSlot.Empty && outputSlot.Empty && !given;
    private bool given;

    public override void Initialize(ICoreAPI api)
    {
        Stoke();
        base.Initialize(api);
        RegisterGameTickListener(_ => Stoke(), 100);
    }

    private void Stoke()
    {
        fuelBurnTime = maxFuelBurnTime = 60;
        maxTemperature = Heat;
        furnaceTemperature = prevFurnaceTemperature = Heat;
        canIgniteFuel = false;
    }

    internal void AddCrucible()
    {
        given = true;
        inputSlot.Itemstack = new ItemStack(Api.World.GetBlock(new AssetLocation("game:crucible-fire-fired")));
        inputSlot.MarkDirty();
        MarkDirty(true);
    }

    public override bool OnTesselation(ITerrainMeshPool mesher, ITesselatorAPI tesselator)
    {
        // The furnace itself is an ordinary block model. Only the crucible has to be added.
        var content = inputStack ?? outputStack;
        if (content?.Block == null || GetRenderProps(content) is not { } look) return false;
        tesselator.TesselateBlock(content.Block, out var mesh);
        mesher.AddMeshData(mesh.ModelTransform(look.Transform).Translate(0, 2 / 16f, 0));
        return false;
    }

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        tree.SetBool("given", given);
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldForResolving)
    {
        base.FromTreeAttributes(tree, worldForResolving);
        given = tree.GetBool("given");
    }
}
