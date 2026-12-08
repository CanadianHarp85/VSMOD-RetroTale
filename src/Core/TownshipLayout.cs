using System;
using System.Collections.Generic;
using System.Linq;

namespace RetroTale.Core;

internal sealed record TownshipBuilding(int X, int Z, int Width, int Depth, int Storeys,
    bool Gable, bool Ruined, string Role, bool Stocked);

internal sealed class TownshipLayout
{
    private static readonly (int X, int Z)[][] Sites =
    [
        [(-18, -18), (-18, -6), (-18, 6), (-18, 18), (8, -18), (8, -6), (8, 6), (8, 18), (20, 6)],
        [(-31, -12), (-19, -12), (-7, -12), (5, -12), (17, -12), (-31, 6), (-19, 6), (-7, 6), (5, 6)],
        [(-14, -20), (-2, -22), (10, -20), (18, -9), (18, 3), (10, 14), (-2, 16), (-14, 14), (-24, 3)],
        [(-27, -22), (-12, -16), (2, -27), (19, -19), (24, -4), (17, 15), (2, 23), (-17, 12), (-29, 5)]
    ];
    private static readonly string[] Rocks = ["granite", "andesite", "basalt", "limestone"];
    private static readonly string[] Woods = ["oak", "pine", "birch", "maple"];
    private static readonly string[] Roles = ["house", "smithy", "granary", "chapel", "storehouse"];

    internal TownshipLayout(int seed)
    {
        var random = new Random(seed);
        Plan = random.Next(Sites.Length);
        Rock = Rocks[random.Next(Rocks.Length)];
        Wood = Woods[random.Next(Woods.Length)];
        int count = random.Next(4, 10);
        int ruined = Math.Clamp((int)Math.Round(count * (0.15 + random.NextDouble() * 0.2)),
            (int)Math.Ceiling(count * 0.15), (int)Math.Floor(count * 0.35));
        var sites = Sites[Plan].OrderBy(_ => random.Next()).Take(count).ToArray();
        var damaged = Enumerable.Range(0, count).OrderBy(_ => random.Next()).Take(ruined).ToHashSet();
        var chests = Enumerable.Range(0, count).OrderBy(_ => random.Next()).Take(random.Next(2, Math.Min(5, count) + 1)).ToHashSet();
        Buildings = sites.Select((site, index) => new TownshipBuilding(
            site.X, site.Z, random.Next(5, 10), random.Next(5, 8), random.Next(1, 3),
            random.Next(2) == 0, damaged.Contains(index), Roles[index % Roles.Length], chests.Contains(index))).ToArray();
    }

    internal int Plan { get; }
    internal string Rock { get; }
    internal string Wood { get; }
    internal IReadOnlyList<TownshipBuilding> Buildings { get; }

    internal bool IsPath(int x, int z)
    {
        if (Math.Abs(x) <= 4 && Math.Abs(z) <= 4) return true;
        return Plan switch
        {
            0 => Math.Abs(x) <= 2 || Math.Abs(z) <= 2,
            1 => Math.Abs(z) <= 2,
            2 => Math.Abs(Math.Max(Math.Abs(x), Math.Abs(z)) - 11) <= 1 || Math.Abs(x) <= 1,
            _ => Math.Abs(z - x / 3) <= 1
        };
    }
}
