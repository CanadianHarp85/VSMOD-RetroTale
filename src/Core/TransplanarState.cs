using System;
using System.Collections.Generic;
using System.Linq;

namespace RetroTale.Core;

public sealed record DestinationDefinition(string Id, string Name, string Color,
    int? VisitMinutes, Dictionary<string, int> Focus, string Kind,
    bool Bulk = false, int MinimumEidolons = 0, bool Implemented = false,
    string? Lighting = null, string? FungalPalette = null, bool GiantMushrooms = true, bool GiantRockPillars = false);
public sealed record FocusItem(string AssetCode, string Category);
public sealed record LinkState(Guid Id, string DestinationId, string DimensionCode,
    string Color, long OpenedAtUnixMs, long? ExpiresAtUnixMs, int Seed = 0,
    int TemporalGears = 0, long? DestinationExpiresAtUnixMs = null)
{
    public bool IsOpen(long now) => ExpiresAtUnixMs is null || now < ExpiresAtUnixMs.Value;
    public long VisitDeadline => DestinationExpiresAtUnixMs ?? ExpiresAtUnixMs ?? long.MaxValue;

    public LinkState? AddTemporalGear(long now, int? baseMinutes)
    {
        if (baseMinutes is null || ExpiresAtUnixMs is not long expiry || expiry <= now)
            return null;
        if (TemporalGears >= 3)
            return baseMinutes > 40 && TemporalGears == 3
                ? this with { TemporalGears = 4, ExpiresAtUnixMs = null, DestinationExpiresAtUnixMs = null }
                : null;

        long activeTime = 2 * (expiry - now);
        long destinationTime = 2 * (VisitDeadline - now);
        return this with
        {
            TemporalGears = TemporalGears + 1,
            ExpiresAtUnixMs = now + activeTime,
            DestinationExpiresAtUnixMs = now + destinationTime + destinationTime / 20
        };
    }
}

// Server adapter must validate actual stacks, own mutations, and persist links and return records.
// Categories are semantic identifiers, not engine asset codes.
public sealed class TransplanarState
{
    public const int ChannelCount = 16;
    public const int MateraTarget = 250;
    public const int MinimumMateraTotal = 1250;
    public const int MinimumMateraCategories = 5;
    public const long SneakMilliseconds = 3000;
    public static readonly IReadOnlyDictionary<string, int> RepairTargets =
        new System.Collections.ObjectModel.ReadOnlyDictionary<string, int>(
            new Dictionary<string, int>(StringComparer.Ordinal) {
                ["temporal-gear"] = 2, ["metal-parts"] = 5, ["metal-scrap"] = 15 });
    public static readonly IReadOnlyList<string> MateraCategories =
        Array.AsReadOnly(new[] { "soil", "stone", "water", "rot", "mushrooms", "gravel-sand", "nature" });
    public Dictionary<string, int> Repairs { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> Matera { get; set; } = new(StringComparer.Ordinal);
    public List<FocusItem> Focus { get; set; } = new();
    public bool HasSanzu { get; set; }
    public LinkState? Link { get; set; }
    public Guid? LastWearLink { get; set; }
    public bool Repaired => RepairTargets.All(p => Repairs.GetValueOrDefault(p.Key) >= p.Value);
    public int MateraTotal => MateraCategories.Sum(k => Math.Clamp(Matera.GetValueOrDefault(k), 0, MateraTarget));
    public int NonemptyMateraCategories => MateraCategories.Count(k => Matera.GetValueOrDefault(k) > 0);
    // Historical name: indicates sufficient Matera for activation, not maximum storage.
    public bool FullMatera => MateraTotal >= MinimumMateraTotal && NonemptyMateraCategories >= MinimumMateraCategories;
    public bool Ready => Repaired && FullMatera && HasSanzu;

    // The game adapter consumes the validated bottled rift only if installation succeeds.
    public bool TryInstallSanzu()
    {
        if (HasSanzu || Link != null) return false;
        HasSanzu = true;
        return true;
    }

    public int ContributeRepair(string category, int offered)
    {
        if (Link != null || !RepairTargets.TryGetValue(category, out int target)) return 0;
        return Contribute(Repairs, category, target, offered);
    }
    public int ContributeMatera(string category, int offered)
    {
        if (Link != null || !MateraCategories.Contains(category)) return 0;
        return Contribute(Matera, category, MateraTarget, offered);
    }
    public bool ReplenishMatera()
    {
        if (Link != null) return false;
        foreach (string category in MateraCategories) Matera[category] = MateraTarget;
        return true;
    }

    private static int Contribute(Dictionary<string, int> target, string category, int max, int offered)
    {
        int current = Math.Clamp(target.GetValueOrDefault(category), 0, max);
        int used = Math.Min(Math.Max(0, offered), max - current);
        target[category] = current + used;
        return used;
    }
    public bool TryAddFocus(FocusItem item)
    {
        if (Link != null || Focus.Count >= ChannelCount ||
            string.IsNullOrWhiteSpace(item.AssetCode) || string.IsNullOrWhiteSpace(item.Category)) return false;
        Focus.Add(item);
        return true;
    }
    public FocusItem? RemoveFocus(int index)
    {
        if (Link != null || index < 0 || index >= Focus.Count) return null;
        var item = Focus[index]; Focus.RemoveAt(index); return item;
    }
    public DestinationDefinition? Match(IEnumerable<DestinationDefinition> definitions)
    {
        if (!Ready || Link != null) return null;
        return MatchRecipe(definitions);
    }
    public DestinationDefinition? MatchRecipe(IEnumerable<DestinationDefinition> definitions)
    {
        if (Focus.Count == 0 || Focus.Count > ChannelCount) return null;
        var counts = Focus.GroupBy(x => x.Category, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        var matches = definitions.Where(d => d.Focus.Count == counts.Count &&
            d.Focus.All(p => p.Value > 0 && counts.GetValueOrDefault(p.Key) == p.Value)).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }
    // Call only after the unique fresh instance has been provisioned successfully.
    // The game adapter must make consumption and persistence atomic.
    public bool CommitLink(DestinationDefinition destination, Guid id, string dimensionCode, long now, int seed = 0)
    {
        if (id == Guid.Empty || string.IsNullOrWhiteSpace(dimensionCode) ||
            Match(new[] { destination }) == null ||
            (destination.VisitMinutes is <= 0 || (destination.Kind == "void" && destination.VisitMinutes != null))) return false;
        long? expires = destination.VisitMinutes is int minutes
            ? checked(now + minutes * 60_000L) : null;
        Link = new LinkState(id, destination.Id, dimensionCode, destination.Color, now, expires, seed);
        Focus.Clear();
        return true;
    }
    public IReadOnlyDictionary<string, int> ApplyForcedExtractionWear(Guid linkId, Random random,
        int minCategories = 1, int maxCategories = 3, int minAmount = 10, int maxAmount = 50)
    {
        var lost = new Dictionary<string, int>(StringComparer.Ordinal);
        if (Link?.Id != linkId || Link.ExpiresAtUnixMs is null || LastWearLink == linkId) return lost;
        if (minCategories < 1 || maxCategories < minCategories || maxCategories > MateraCategories.Count ||
            minAmount < 1 || maxAmount < minAmount || maxAmount > MateraTarget)
            throw new ArgumentOutOfRangeException(nameof(minCategories));
        var pool = MateraCategories.Where(k => Matera.GetValueOrDefault(k) > 0).ToList();
        if (pool.Count == 0) return lost;
        int count = random.Next(Math.Min(minCategories, pool.Count), Math.Min(maxCategories, pool.Count) + 1);
        for (int i = 0; i < count; i++)
        {
            int index = random.Next(pool.Count);
            string category = pool[index]; pool.RemoveAt(index);
            int current = Math.Clamp(Matera.GetValueOrDefault(category), 0, MateraTarget);
            int amount = Math.Min(current, random.Next(minAmount, maxAmount + 1));
            Matera[category] = current - amount; lost[category] = amount;
        }
        if (!FullMatera) HasSanzu = false;
        LastWearLink = linkId;
        return lost;
    }
    // Call only after all occupants have safe evacuation/recovery.
    public bool CloseLink(Guid linkId)
    {
        if (Link?.Id != linkId) return false;
        Link = null; return true;
    }
}

public sealed class SneakTracker
{
    public const long ReturnPadMilliseconds = 250;
    public const double ReturnPadVerticalTolerance = 0.75;
    private Guid link;
    private string? platform;
    private long? start;
    private bool fired;
    public bool Update(Guid linkId, string platformId, bool onPlatformAndSneaking, long monotonicMs) =>
        UpdateHold(linkId, platformId, onPlatformAndSneaking, monotonicMs, TransplanarState.SneakMilliseconds);

    public bool UpdateReturnPad(Guid linkId, string padId, bool crouching, bool grounded,
        double feetAbovePad, long monotonicMs)
    {
        // Start on the pad. A hit can briefly lift the player without taking them off its column.
        bool startedHere = link == linkId && platform == padId && start.HasValue;
        bool onPad = feetAbovePad >= -0.05 &&
            ((grounded && feetAbovePad <= 0.05) ||
             (startedHere && feetAbovePad <= ReturnPadVerticalTolerance));
        return UpdateHold(linkId, padId, crouching && onPad, monotonicMs, ReturnPadMilliseconds);
    }

    private bool UpdateHold(Guid linkId, string platformId, bool onPlatformAndSneaking, long monotonicMs,
        long requiredMilliseconds)
    {
        if (!onPlatformAndSneaking || linkId == Guid.Empty) { Reset(); return false; }
        if (link != linkId || platform != platformId || start is null || monotonicMs < start.Value)
        {
            link = linkId; platform = platformId; start = monotonicMs; fired = false;
            return false;
        }
        if (fired || monotonicMs - start.Value < requiredMilliseconds) return false;
        fired = true; return true;
    }
    public void Reset() { link = Guid.Empty; platform = null; start = null; fired = false; }
}
public static class VisitRules
{
    public static bool KeepInventory(string destinationKind, bool fellIntoVoid) =>
        !(destinationKind == "void" && fellIntoVoid);
    public static bool ShowGreatHand(string destinationKind) => destinationKind != "void";
    // For extraction only; this does not govern Stand Resolute ambient apparitions.
    public static bool ShowExtractionHand(LinkState link, string destinationKind) =>
        link.ExpiresAtUnixMs.HasValue && ShowGreatHand(destinationKind);
    public static int[] WarningThresholds => new[] { 300, 60, 30, 10 };
    public static string EntryNotice(string kind, int? visitMinutes = null) => kind == "void"
        ? "No visit time limit. Death keeps items except falling into the Void, which loses items normally."
        : (visitMinutes == null ? "No visit time limit. " : "") +
          "Death in this destination retains your items. Falling into the Void is the exception.";
}

// Timer only. Actual storage and transfer must be implemented atomically by the game adapter.
public sealed class LootbagTimer
{
    public const int Columns = 12;
    public const int Rows = 2;
    public const int Slots = Columns * Rows;
    public const int BloatbagRows = 60;
    public const int BloatbagSlots = Columns * BloatbagRows;
    public const int FuzzPerUpgrade = 8;
    public const long TearAfterMs = 600_000;
    public long ElapsedOverworldMs { get; set; }
    public bool Advance(bool hasContents, bool inTrueOverworld, long elapsedMs)
    {
        if (!hasContents) { ElapsedOverworldMs = 0; return false; }
        if (inTrueOverworld && elapsedMs > 0)
            ElapsedOverworldMs += Math.Min(elapsedMs, Math.Max(0, TearAfterMs - ElapsedOverworldMs));
        return inTrueOverworld && ElapsedOverworldMs >= TearAfterMs;
    }
}
