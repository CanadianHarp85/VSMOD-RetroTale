using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace RetroTale;

internal static class GroundHover
{
    private const double Clearance = .65;
    private const double MaximumRise = .045;
    private const double MaximumFall = .085;

    internal static void Update(EntityAgent entity)
    {
        var blockAccessor = entity.World.BlockAccessor;
        var pos = entity.Pos.AsBlockPos;
        for (int down = 0; down <= 4; down++, pos.Y--)
        {
            if (!blockAccessor.IsValidPos(pos)) break;
            var boxes = blockAccessor.GetBlock(pos).GetCollisionBoxes(blockAccessor, pos);
            if (boxes == null) continue;

            double x = entity.Pos.X - pos.X, z = entity.Pos.Z - pos.Z;
            double floor = double.NegativeInfinity;
            foreach (var box in boxes)
            {
                double top = pos.Y + box.Y2;
                if (x >= box.X1 && x <= box.X2 && z >= box.Z1 && z <= box.Z2 && top <= entity.Pos.Y + .1)
                    floor = Math.Max(floor, top);
            }
            if (double.IsNegativeInfinity(floor)) continue;

            double error = floor + Clearance - entity.Pos.Y;
            entity.Pos.Motion.Y = Math.Abs(error) < .035
                ? 0
                : Math.Clamp(error * .23, -MaximumFall, MaximumRise);
            return;
        }

        entity.Pos.Motion.Y = -MaximumFall;
    }
}
