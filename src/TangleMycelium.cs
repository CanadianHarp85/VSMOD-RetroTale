using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace RetroTale;

public sealed class TangleMycelium : BlockEntity
{
    private double nextFruiting;
    private Block mushroom = null!;

    public override void Initialize(ICoreAPI api)
    {
        base.Initialize(api);
        if (api.Side != EnumAppSide.Server) return;
        var species = Block.Variant["fungus"];
        mushroom = api.World.GetBlock(new AssetLocation($"game:mushroom-{species}-normal"))
            ?? throw new InvalidOperationException($"Missing Tanglewood mushroom {species}.");
        RegisterGameTickListener(Tick, 30000);
    }

    private void Tick(float dt)
    {
        var world = Api.World;
        var accessor = world.BlockAccessor;
        var above = Pos.UpCopy();
        if (accessor.GetBlock(above).Id != 0 || accessor.GetBlock(above, BlockLayersAccess.Fluid).IsLiquid()) return;
        double now = world.Calendar.TotalDays;
        if (nextFruiting == 0)
        {
            // Vanilla mycelium rolls a 10–20 in-game day growing period.
            nextFruiting = now + 1 + world.Rand.NextDouble();
            MarkDirty();
        }
        else if (now >= nextFruiting)
        {
            accessor.SetBlock(mushroom.Id, above);
            nextFruiting = 0;
            MarkDirty();
        }
    }

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        tree.SetDouble("nextFruiting", nextFruiting);
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor world)
    {
        base.FromTreeAttributes(tree, world);
        nextFruiting = tree.GetDouble("nextFruiting");
    }
}
