using System;

namespace RetroTale.Core;

internal sealed class RustLayout(int seed, string destination)
{
    internal const int TowerX = -10, TowerZ = -20, TowerTop = 22, DiscRadius = 143;

    private double Phase => (seed & 127) / 17d;

    internal bool Inside(int x, int z)
    {
        if (destination != "discus") return Math.Max(Math.Abs(x), Math.Abs(z)) <= 43;
        double edge = DiscRadius - 4 + 2 * Math.Sin(Math.Atan2(z, x) * 7 + Phase);
        return x * x + z * z <= edge * edge;
    }

    internal int FloorAt(int x, int z)
    {
        if (Math.Max(Math.Abs(x), Math.Abs(z)) < 17 ||
            Math.Max(Math.Abs(x - TowerX), Math.Abs(z - TowerZ)) < 12) return 0;
        return (int)Math.Round(1.5 * Math.Sin(x * .089 + Phase) * Math.Cos(z * .073 - Phase));
    }

    internal int HollowRoute(int x) => (int)Math.Round(8 * Math.Sin(x * .105 + Phase) - 8 * Math.Sin(Phase));

    internal bool HollowOpen(int x, int z) => Math.Abs(z - HollowRoute(x)) < 5 ||
        InCircle(x, z, 0, 0, 9) || InCircle(x, z, 23, HollowRoute(23), 9) ||
        InCircle(x, z, -23, HollowRoute(-23), 9) ||
        InCircle(x, z, 34, HollowRoute(34), 6) || InCircle(x, z, -34, HollowRoute(-34), 6);

    internal static bool DiscSanctum(int x, int z, int margin = 0) =>
        Math.Abs(x) <= 9 + margin && Math.Abs(z + 8) <= 8 + margin;

    internal static int Ramp(int x, int z)
    {
        int dx = x - TowerX, dz = z - TowerZ;
        int range = Math.Max(Math.Abs(dx), Math.Abs(dz));
        if (range is < 8 or > 10) return 0;
        int index = (dx, dz) switch
        {
            (var xx, var zz) when zz == range => range - xx,
            (var xx, var zz) when xx == -range => 2 * range + range - zz,
            (var xx, var zz) when zz == -range => 4 * range + range + xx,
            _ => 6 * range + range + dz
        };
        return Math.Clamp(1 + index * TowerTop / (range * 8), 1, TowerTop);
    }

    internal uint Hash(int x, int z)
    {
        uint value = unchecked((uint)(seed ^ (x * 73856093) ^ (z * 19349663)));
        value = unchecked((value ^ (value >> 16)) * 0x7feb352du);
        value = unchecked((value ^ (value >> 15)) * 0x846ca68bu);
        return value ^ (value >> 16);
    }

    private static bool InCircle(int x, int z, int cx, int cz, int radius) =>
        (x - cx) * (x - cx) + (z - cz) * (z - cz) < radius * radius;
}
