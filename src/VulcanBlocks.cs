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
        if (world.BlockAccessor.GetBlockEntity(blockSel.Position) is VulcanBloomery bloomery &&
            (bloomery.TryTake(byPlayer) || bloomery.TryFeed(byPlayer))) return true;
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
        if (world.BlockAccessor.GetBlockEntity(selection.Position) is not VulcanBloomery bloomery) return help;
        if (bloomery.TakesGears) help = [.. help, new WorldInteraction
        {
            ActionLangCode = "retrotale:blockhelp-vulcan-gears", MouseButton = EnumMouseButton.Right,
            Itemstacks = [new ItemStack(world.GetItem(new AssetLocation("game:gear-temporal")))]
        }];
        return bloomery.Holding
            ? [new WorldInteraction { ActionLangCode = "retrotale:blockhelp-vulcan-take", MouseButton = EnumMouseButton.Right, RequireFreeHand = true }, .. help] : help;
    }
}

public sealed class VulcanBloomery : BlockEntityBloomery
{
    private static readonly AccessTools.FieldRef<BlockEntityBloomery, InventoryGeneric> inventory =
        AccessTools.FieldRefAccess<BlockEntityBloomery, InventoryGeneric>("bloomeryInv");
    private static readonly AccessTools.FieldRef<BlockEntityBloomery, bool> alight = AccessTools.FieldRefAccess<BlockEntityBloomery, bool>("burning");
    private static readonly AccessTools.FieldRef<BlockEntityBloomery, double> alightFrom = AccessTools.FieldRefAccess<BlockEntityBloomery, double>("burningStartTotalDays");
    private static readonly AccessTools.FieldRef<BlockEntityBloomery, double> alightUntil = AccessTools.FieldRefAccess<BlockEntityBloomery, double>("burningUntilTotalDays");
    internal const int GearsNeeded = 60, FuelNeeded = 6;
    private const double SmeltDays = 5 / 12.0;
    private static readonly AssetLocation Gear = new("game", "gear-temporal");
    private InventoryGeneric Slots => inventory(this);
    internal bool Holding => !IsBurning && (gears > 0 || Slots.Any(slot => !slot.Empty));

    internal bool TakesGears => !IsBurning && !molten && gears < GearsNeeded && Slots[1].Empty && Slots[2].Empty;

    // Temporal gears don't stack, so they are only counted. A tempest never touches the ore slots.
    private int gears;
    private double tempestUntil;
    private bool molten;

    public override void Initialize(ICoreAPI api)
    {
        base.Initialize(api);
        if (api.Side == EnumAppSide.Server) RegisterGameTickListener(_ => Kindle(), 500);
    }

    /// <summary>Six lumps of fuel, and as much ore as they can smelt, set it alight.</summary>
    private void Kindle()
    {
        if (gears > 0 || molten)
        {
            Brew();
            return;
        }
        if (IsBurning || Slots[0].StackSize < FuelNeeded || Slots[1].Empty || !Slots[2].Empty || CanAdd(Slots[1].Itemstack)) return;
        if (TryIgnite()) Api.World.PlaySoundAt(new AssetLocation("game:sounds/environment/fire"), Pos, 0, null, true, 16, .6f);
    }

    /// <summary>Sixty temporal gears become Molten Tempest, which needs an ingot mold in front to run into.</summary>
    private void Brew()
    {
        double now = Api.World.Calendar.TotalDays;
        if (molten)
        {
            Pour();
            return;
        }
        if (IsBurning)
        {
            if (now < tempestUntil) return;
            alight(this) = false;
            alightUntil(this) = 0;
            gears = 0;
            Slots[0].Itemstack = null;
            molten = true;
            updateSoundState();
            MarkDirty();
            Pour();
            return;
        }
        if (gears < GearsNeeded || Slots[0].StackSize < FuelNeeded || EmptyMold() == null ||
            Api.World.BlockAccessor.GetBlock(Pos.UpCopy()).Code.Path != "vulcanbloomerychimney") return;
        tempestUntil = now + SmeltDays;
        alight(this) = true;
        alightFrom(this) = now;
        // The game would look for ore once its own time is up, so only tempestUntil ends this fire.
        alightUntil(this) = now + 1e6;
        updateSoundState();
        MarkDirty();
        Api.World.PlaySoundAt(new AssetLocation("game:sounds/environment/fire"), Pos, 0, null, true, 16, .6f);
    }

    private BlockEntityIngotMold? EmptyMold() =>
        BlockFacing.FromCode(Block.LastCodePart())?.Opposite is { } front &&
        Api.World.BlockAccessor.GetBlockEntity(Pos.AddCopy(front)) is BlockEntityIngotMold mold &&
        (mold is { ShatteredLeft: false, FillLevelLeft: 0 } || mold is { QuantityMolds: > 1, ShatteredRight: false, FillLevelRight: 0 }) ? mold : null;

    private void Pour()
    {
        if (EmptyMold() is not { } mold) return;
        molten = false;
        var tempest = new ItemStack(Api.World.GetItem(MoltenTempest.Metal));
        tempest.Collectible.SetTemperature(Api.World, tempest, MoltenTempest.PourHeat, false);
        (tempest.Attributes["temperature"] as ITreeAttribute)?.SetFloat("cooldownSpeed", 300);
        if (mold is { ShatteredLeft: false, FillLevelLeft: 0 })
        {
            mold.ContentsLeft = tempest;
            mold.FillLevelLeft = mold.RequiredUnits;
        }
        else
        {
            mold.ContentsRight = tempest;
            mold.FillLevelRight = mold.RequiredUnits;
        }
        mold.MarkDirty(true);
        MarkDirty();
        Api.World.PlaySoundAt(new AssetLocation("game:sounds/pourmetal"), mold.Pos, 0, null);
    }

    /// <summary>Takes temporal gears, and the fuel to melt them. With Ctrl held every gear the player carries goes in.</summary>
    internal bool TryFeed(IPlayer player)
    {
        var hand = player.InventoryManager.ActiveHotbarSlot;
        if (hand.Empty || IsBurning) return false;
        bool all = player.Entity.Controls.CtrlKey;
        if (hand.Itemstack.Collectible.Code == Gear)
        {
            if (molten || !Slots[1].Empty || !Slots[2].Empty || gears >= GearsNeeded) return true;
            if (Api.Side == EnumAppSide.Client) return true;
            Load(hand);
            if (all)
                foreach (string name in new[] { GlobalConstants.hotBarInvClassName, GlobalConstants.backpackInvClassName })
                    foreach (var slot in player.InventoryManager.GetOwnInventory(name) ?? Enumerable.Empty<ItemSlot>())
                        if (slot.Itemstack?.Collectible.Code == Gear) Load(slot);
            Api.World.PlaySoundAt(new AssetLocation("game:sounds/block/ingot"), Pos, 0, null);
            MarkDirty();
            return true;
        }
        if (gears == 0 && !molten) return false;
        // With gears inside there is room for fuel, but not for ore.
        if (!molten && hand.Itemstack.Collectible.GetCombustibleProperties(Api.World, hand.Itemstack, null) is { BurnTemperature: >= 1200, BurnDuration: > 30 } &&
            Api.Side == EnumAppSide.Server && hand.TryPutInto(Api.World, Slots[0], Math.Min(FuelNeeded - Slots[0].StackSize, all ? 5 : 1)) > 0)
        {
            Api.World.PlaySoundAt(new AssetLocation("game:sounds/block/charcoal"), Pos, 0, null);
            hand.MarkDirty();
            MarkDirty();
        }
        return true;

        void Load(ItemSlot slot)
        {
            int moved = Math.Min(GearsNeeded - gears, all ? slot.StackSize : 1);
            if (moved <= 0) return;
            slot.TakeOut(moved);
            slot.MarkDirty();
            gears += moved;
        }
    }

    private void GiveBackGears(IPlayer? player)
    {
        for (; gears > 0; gears--)
        {
            var gear = new ItemStack(Api.World.GetItem(Gear));
            if (player == null || !player.InventoryManager.TryGiveItemstack(gear, true)) Api.World.SpawnItemEntity(gear, Pos.ToVec3d().Add(.5, 1.2, .5));
        }
    }

    public override void OnBlockBroken(IPlayer? byPlayer = null)
    {
        base.OnBlockBroken(byPlayer);
        if (Api.Side == EnumAppSide.Server) GiveBackGears(null);
    }

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        tree.SetInt("gears", gears);
        tree.SetDouble("tempestUntil", tempestUntil);
        tree.SetBool("molten", molten);
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldForResolving)
    {
        base.FromTreeAttributes(tree, worldForResolving);
        gears = tree.GetInt("gears");
        tempestUntil = tree.GetDouble("tempestUntil");
        molten = tree.GetBool("molten");
    }

    /// <summary>An empty hand takes the finished metal first. Sneaking also takes back ore and fuel that isn't burning yet.</summary>
    internal bool TryTake(IPlayer player)
    {
        if (!player.InventoryManager.ActiveHotbarSlot.Empty || IsBurning) return false;
        if (gears > 0 && player.Entity.Controls.ShiftKey)
        {
            if (Api.Side == EnumAppSide.Client) return true;
            GiveBackGears(player);
            MarkDirty();
            return true;
        }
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
        if (gears > 0 || molten)
        {
            if (molten) dsc.AppendLine(Lang.Get("retrotale:vulcan-tempest-waiting"));
            else if (IsBurning) dsc.AppendLine(Lang.Get("retrotale:vulcan-tempest-burning"));
            else
            {
                dsc.AppendLine(Lang.Get("retrotale:vulcan-tempest-gears", gears, GearsNeeded));
                dsc.AppendLine(Lang.Get("retrotale:vulcan-tempest-fuel", Slots[0].StackSize, FuelNeeded));
                if (EmptyMold() == null) dsc.AppendLine(Lang.Get("retrotale:vulcan-tempest-mold"));
            }
            return;
        }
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
    // Titanium melts at 1668 degrees. No ordinary fire gets that hot.
    internal const int Heat = 1700;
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
