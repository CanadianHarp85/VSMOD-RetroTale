namespace RetroTale.Core;

/// <summary>Finds a one-to-one assignment of supplied focus items to recipe slots.</summary>
public static class FocusAssignment
{
    public static string[]? Match(int itemCount, IReadOnlyDictionary<string, int> recipe,
        Func<int, string, bool> accepts)
    {
        if (itemCount is <= 0 or > TransplanarState.ChannelCount ||
            recipe.Values.Any(n => n <= 0 || n > itemCount) ||
            recipe.Values.Sum(n => (long)n) != itemCount) return null;

        var categories = recipe.Keys.ToArray();
        var slots = categories.SelectMany((category, index) => Enumerable.Repeat(index, recipe[category])).ToArray();
        var owners = Enumerable.Repeat(-1, itemCount).ToArray();
        var eligible = Enumerable.Range(0, itemCount)
            .Select(i => categories.Select(category => accepts(i, category)).ToArray()).ToArray();

        for (int item = 0; item < itemCount; item++)
            if (!Assign(item, new bool[itemCount])) return null;

        var result = new string[itemCount];
        for (int slot = 0; slot < slots.Length; slot++)
            result[owners[slot]] = categories[slots[slot]];
        return result;

        bool Assign(int item, bool[] seen)
        {
            for (int slot = 0; slot < slots.Length; slot++)
            {
                if (seen[slot] || !eligible[item][slots[slot]]) continue;
                seen[slot] = true;
                if (owners[slot] >= 0 && !Assign(owners[slot], seen)) continue;
                owners[slot] = item;
                return true;
            }
            return false;
        }
    }
}
