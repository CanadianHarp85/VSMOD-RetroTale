using System;

namespace RetroTale.Core;

internal sealed class MycodomLayout(int seed)
{
    internal static readonly (int Min, int Max)[] MushroomHeights = [(8, 14), (5, 9), (4, 7), (3, 6)];
    internal const int Radius = 44;
    internal bool Arrival(int x, int z) => Math.Max(Math.Abs(x), Math.Abs(z)) <= 5;

    internal int Ground(int x, int z) => Arrival(x, z) ? 0 :
        (int)Math.Round(2 * Noise(x, z, 13, 1) + 2 * Noise(x, z, 21, 2) - 2);

    internal int Ceiling(int x, int z) => 21 + (int)Math.Round(7 * Noise(x, z, 17, 3));

    internal bool Wall(int x, int z) =>
        Math.Sqrt(x * x + z * z) >= Radius - 5 * Noise(x, z, 12, 4);

    internal bool Pool(int x, int z) => !Arrival(x, z) && Ground(x, z) < 0 && Noise(x, z, 12, 5) > .49;

    internal (int X, int Z, int Kind, int Height) Feature(int cellX, int cellZ, bool pillars)
    {
        int x = cellX * 10 + 3 + (int)(Hash(cellX, cellZ, 8) % 4);
        int z = cellZ * 10 + 3 + (int)(Hash(cellX, cellZ, 9) % 4);
        int kind = (int)(Hash(cellX, cellZ, 10) % 4);
        var (min, max) = MushroomHeights[kind];
        int height = pillars ? 14 + (int)(Hash(x, z, 11) % 16) : min + (int)(Hash(x, z, 11) % (max - min + 1));
        if (Math.Max(Math.Abs(x), Math.Abs(z)) < 11 || Wall(x, z) || Pool(x, z) || Hash(x, z, 12) % 5 == 0)
            height = 0;
        return (x, z, kind, height);
    }

    internal uint Hash(int x, int z, int salt)
    {
        uint value = unchecked((uint)(seed + x * 73856093 + z * 19349663 + salt * 83492791));
        value = unchecked((value ^ (value >> 16)) * 0x7feb352du);
        value = unchecked((value ^ (value >> 15)) * 0x846ca68bu);
        return value ^ (value >> 16);
    }

    private double Noise(int x, int z, int scale, int salt)
    {
        int a = (int)Math.Floor((double)x / scale);
        int b = (int)Math.Floor((double)z / scale);
        double u = (double)x / scale - a, v = (double)z / scale - b;
        u *= u * (3 - 2 * u);
        v *= v * (3 - 2 * v);
        double top = Hash(a, b, salt) * (1 - u) + Hash(a + 1, b, salt) * u;
        double bottom = Hash(a, b + 1, salt) * (1 - u) + Hash(a + 1, b + 1, salt) * u;
        return (top * (1 - v) + bottom * v) / uint.MaxValue;
    }
}
