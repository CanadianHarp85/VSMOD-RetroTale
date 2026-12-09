using System;

namespace RetroTale.Core;

internal sealed class VoidLayout(int seed, string destination)
{
    private static readonly (int X, int Z)[] Arms = [(31, 7), (-28, -15), (-9, 29), (8, -31)];
    private static readonly (int X, int Z)[] Rooms = [(0, 0), (0, 20), (22, 20), (23, -13), (-23, 8), (-25, -21)];

    internal IEnumerable<(int X, int Z)> CreatureSites()
    {
        if (destination == "void-monarchium")
        {
            foreach (var room in Rooms.Skip(1)) yield return room;
            yield break;
        }
        foreach (var (x, z) in Arms)
            yield return destination == "voidspires" ? (x / 2, z / 2) : (TangleArmX(x, z), z);
    }

    private int TangleArmX(int x, int z) => x + (int)(Hash(x, 0, z) % 7) - 3;

    internal int Stone(int x, int y, int z)
    {
        if (destination == "voidspires")
        {
            if (y is >= -6 and <= 0) return 1;
            foreach (var (cx, cz) in Arms)
            {
                int px = cx * 3 / 4, pz = cz * 3 / 4;
                int height = 17 + (int)(Hash(cx, 0, cz) % 12);
                int width = y < height / 2 ? 3 : 2;
                if (y > 0 && y <= height && DistanceSquared(x, z, px, pz) <= width * width) return 1;
                if (Hovel(x, y, z, cx / 2, cz / 2)) return 1;
            }
            return 0;
        }

        if (destination == "void-monarchium")
        {
            foreach (var (cx, cz) in Rooms)
            {
                int dx = Math.Abs(x - cx), dz = Math.Abs(z - cz);
                if (dx > 8 || dz > 8 || y < -2 || y > 9) continue;
                if (y <= 0 || y == 9 || ((dx == 8 || dz == 8) && dx > 2 && dz > 2)) return 1;
            }
            return y is -1 or 0 && (Math.Abs(x) <= 2 && z is >= 0 and <= 20 ||
                Math.Abs(z - 20) <= 2 && x is >= 0 and <= 22) ? 1 : 0;
        }

        if (y is <= 0 and >= -4 && DistanceSquared(x, z, 0, 0) <= 81) return 1;
        for (int i = 0; i < Arms.Length; i++)
        {
            var (cx, cz) = Arms[i];
            cx = TangleArmX(cx, cz);
            int bx = cx / 2 - cz / 5, bz = cz / 2 + cx / 5;
            if (y > 0)
            {
                if (Hovel(x, y, z, cx, cz)) return 1;
                continue;
            }
            if (y >= -4 && DistanceSquared(x, z, cx, cz) <= 36) return 1;
            if (y >= -3 && (NearSegment(x, z, 0, 0, bx, bz, 2.6) ||
                NearSegment(x, z, bx, bz, cx, cz, 2.6) ||
                NearSegment(x, z, bx, bz, bx - cz / 4, bz + cx / 4, 1.9)))
                return y == -1 ? 2 : 1;
        }
        return 0;
    }

    private static bool Hovel(int x, int y, int z, int cx, int cz)
    {
        if (y is < 1 or > 6) return false;
        int dx = x - cx, dz = z - cz;
        int radius = y <= 3 ? 5 : 8 - y;
        int distance = dx * dx + dz * dz;
        if (distance > radius * radius) return false;
        bool doorway = Math.Abs(cx) >= Math.Abs(cz)
            ? dx * Math.Sign(cx) < 0 && Math.Abs(dz) <= 1
            : dz * Math.Sign(cz) < 0 && Math.Abs(dx) <= 1;
        return y == 6 || ((y > 3 || !doorway) && distance >= (radius - 1) * (radius - 1));
    }

    internal int Ore(int x, int y, int z, bool timed)
    {
        int gx = (int)Math.Floor(x / 6d), gy = (int)Math.Floor(y / 4d), gz = (int)Math.Floor(z / 6d);
        uint roll = Hash(gx, gy, gz);
        // Base deposit chance is 4% per cell. Scale frequency while keeping the same vein footprint.
        if (roll % 1000 >= (timed ? 60 : 44)) return 0;
        int dx = x - (gx * 6 + 2), dy = y - (gy * 4 + 2), dz = z - (gz * 6 + 2);
        return dx * dx + 2 * dy * dy + dz * dz <= 3 ? 1 + (int)((roll / 1000) % 2) : 0;
    }

    private static int DistanceSquared(int x, int z, int cx, int cz) => (x - cx) * (x - cx) + (z - cz) * (z - cz);

    private static bool NearSegment(int x, int z, int ax, int az, int bx, int bz, double width)
    {
        int dx = bx - ax, dz = bz - az;
        double progress = Math.Clamp(((x - ax) * dx + (z - az) * dz) / (double)(dx * dx + dz * dz), 0, 1);
        double rx = x - ax - progress * dx, rz = z - az - progress * dz;
        return rx * rx + rz * rz <= width * width;
    }

    internal uint Hash(int x, int y, int z)
    {
        uint value = unchecked((uint)(seed ^ (x * 73856093) ^ (z * 19349663) ^ (y * 83492791)));
        value = unchecked((value ^ (value >> 16)) * 0x7feb352du);
        value = unchecked((value ^ (value >> 15)) * 0x846ca68bu);
        return value ^ (value >> 16);
    }
}
