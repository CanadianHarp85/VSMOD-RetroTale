using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace RetroTale;

internal sealed class ValkoyevRecovery
{
    private readonly Dictionary<long, Flight> states = [];
    private readonly CollisionTester collision = new();

    private sealed class Flight(EntityAgent entity)
    {
        public int Dimension = entity.Pos.Dimension;
        public double High = entity.Pos.InternalY;
        public Vec3d? Summit;
        public Vec3d? Landing;
        public bool Ascended;
    }

    internal bool IsRecovering(EntityAgent entity) =>
        states.TryGetValue(entity.EntityId, out var flight) && flight.Summit != null;

    internal void Tick(IServerWorldAccessor world)
    {
        foreach (var entity in world.LoadedEntities.Values.OfType<EntityAgent>())
        {
            if (entity.Code is not ({ Domain: "standresolute", Path: "valkoyev" } or
                { Domain: "retrotale", Path: "resolute-valkoyev" })) continue;
            if (!entity.Alive || entity.Teleporting)
            {
                states.Remove(entity.EntityId);
                continue;
            }
            if (!states.TryGetValue(entity.EntityId, out var flight) || flight.Dimension != entity.Pos.Dimension)
                states[entity.EntityId] = flight = new Flight(entity);
            Advance(entity, flight, world.BlockAccessor);
        }

        foreach (long id in states.Keys.Where(id => !world.LoadedEntities.ContainsKey(id)).ToArray())
            states.Remove(id);
    }

    private void Advance(EntityAgent entity, Flight flight, IBlockAccessor blocks)
    {
        var current = entity.Pos.XYZ;
        if (flight.Summit == null)
        {
            if (entity.OnGround || entity.Swimming) { flight.High = current.Y; return; }
            flight.High = Math.Max(flight.High, current.Y);
            if (flight.High - current.Y <= 8) return;
            var summit = current.AddCopy(0, flight.High + 2 - current.Y, 0);
            if (!ClearPath(entity, blocks, current, summit)) return;
            var landing = FindLanding(entity, blocks, summit);
            if (landing == null) return;
            flight.Summit = summit;
            flight.Landing = landing;
            flight.Ascended = false;
        }

        var target = flight.Ascended ? flight.Landing! : flight.Summit;
        double distance = current.DistanceTo(target);
        double step = Math.Min(distance, flight.Ascended ? .38 : .65);
        var next = distance <= step ? target : current.AddCopy(
            (target.X - current.X) * step / distance,
            (target.Y - current.Y) * step / distance,
            (target.Z - current.Z) * step / distance);
        if (!ClearPath(entity, blocks, current, next))
        {
            flight.Summit = null;
            flight.High = current.Y;
            return;
        }

        entity.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager.StopTasks();
        entity.Pos.Motion.Set(0, 0, 0);
        entity.Pos.SetPosWithDimension(next);
        entity.PositionBeforeFalling.Set(next);

        if (distance > step) return;
        if (!flight.Ascended) flight.Ascended = true;
        else
        {
            flight.Summit = null;
            flight.High = next.Y;
        }
    }

    private Vec3d? FindLanding(EntityAgent entity, IBlockAccessor blocks, Vec3d summit)
    {
        var home = new BlockPos(0).SetAndCorrectDimension(summit);
        for (int radius = 0; radius <= 10; radius++)
        for (int x = -radius; x <= radius; x++)
        for (int z = -radius; z <= radius; z++)
        {
            if (Math.Max(Math.Abs(x), Math.Abs(z)) != radius) continue;
            double dx = home.X + x + .5 - summit.X, dz = home.Z + z + .5 - summit.Z;
            if (dx * dx + dz * dz > 100) continue;
            for (int down = 0; down <= 16; down++)
            {
                var feet = home.AddCopy(x, -down, z);
                if (!blocks.IsValidPos(feet.DownCopy()) || blocks.GetChunkAtBlockPos(feet) == null ||
                    !blocks.GetBlock(feet.DownCopy(), BlockLayersAccess.Solid).SideSolid[BlockFacing.UP.Index] ||
                    blocks.GetBlock(feet, BlockLayersAccess.Fluid).IsLiquid()) continue;
                var landing = new Vec3d(feet.X + .5, feet.InternalY + .04, feet.Z + .5);
                if (landing.Y <= summit.Y && ClearPath(entity, blocks, summit, landing)) return landing;
            }
        }
        return null;
    }

    private bool ClearPath(EntityAgent entity, IBlockAccessor blocks, Vec3d start, Vec3d end)
    {
        int steps = Math.Max(1, (int)Math.Ceiling(start.DistanceTo(end) * 3));
        for (int i = 1; i <= steps; i++)
        {
            double t = i / (double)steps;
            var sample = start.AddCopy((end.X - start.X) * t, (end.Y - start.Y) * t, (end.Z - start.Z) * t);
            var pos = new BlockPos(0).SetAndCorrectDimension(sample);
            if (!blocks.IsValidPos(pos) || blocks.GetChunkAtBlockPos(pos) == null ||
                collision.IsColliding(blocks, entity.CollisionBox, sample, false)) return false;
        }
        return true;
    }
}
