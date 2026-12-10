using System.Text.Json;
using System.Text.RegularExpressions;
using RetroTale.Core;
using Vintagestory.API.Common;

namespace RetroTale;

internal sealed class DestinationCatalog(ICoreAPI api)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private Dictionary<string, DestinationDefinition> definitions = new(StringComparer.Ordinal);
    private Dictionary<string, FocusRule[]> rules = new(StringComparer.Ordinal);

    internal DestinationDefinition Township => definitions[Directive.TownshipId];
    internal DestinationDefinition? Get(string id) => definitions.GetValueOrDefault(id);
    internal int[] WarningSeconds { get; private set; } = [];
    internal bool RetainInventory { get; private set; }
    internal IEnumerable<DestinationDefinition> Implemented => definitions.Values.Where(destination => destination.Implemented);

    internal List<ItemStack>? SampleFocus(DestinationDefinition definition)
    {
        var result = new List<ItemStack>(TransplanarState.ChannelCount);
        foreach (var (category, amount) in definition.Focus)
        {
            var collectible = api.World.Collectibles.FirstOrDefault(value => value.Code != null &&
                rules[category].Any(rule => rule.Matches(value)));
            if (collectible == null) return null;
            for (int i = 0; i < amount; i++) result.Add(new ItemStack(collectible));
        }
        return result;
    }

    internal void Load()
    {
        var travel = Read<TravelRules>("transplanar");
        WarningSeconds = travel.WarningSeconds.OrderDescending().Distinct().ToArray();
        if (WarningSeconds.Length > 31 || WarningSeconds.Any(seconds => seconds <= 0))
            throw new InvalidOperationException("Invalid RetroTale warning schedule.");
        RetainInventory = travel.RetainInventoryExceptVoidFall;
        rules = Read<Dictionary<string, FocusRule[]>>("focuscategories");
        foreach (var (category, group) in rules)
        {
            if (group.Length == 0 || group.Any(rule => rule.Class is not ("block" or "item")))
                throw new InvalidOperationException($"Invalid focus asset rules for {category}.");
        }
        definitions = Read<DestinationDefinition[]>("destinations").ToDictionary(d => d.Id, StringComparer.Ordinal);
        foreach (var destination in definitions.Values)
        {
            if (destination.Focus.Values.Any(n => n <= 0) ||
                destination.Focus.Values.Sum() != TransplanarState.ChannelCount ||
                destination.Focus.Keys.Any(key => !rules.ContainsKey(key)))
                throw new InvalidOperationException($"Invalid focus recipe for {destination.Id}.");
        }
    }

    internal void ValidateAssets()
    {
        var keys = definitions.Values.Where(destination => destination.Implemented)
            .SelectMany(destination => destination.Focus.Keys).Distinct(StringComparer.Ordinal);
        var collectibles = api.World.Collectibles.Where(collectible => collectible.Code != null).ToArray();
        foreach (string category in keys)
        foreach (var rule in rules[category])
        {
            if (rule.Code.StartsWith("game:", StringComparison.Ordinal) &&
                !collectibles.Any(rule.Matches))
                throw new InvalidOperationException($"No Vintage Story {rule.Class} matches {rule.Code} for RetroTale focus {category}.");
        }
    }

    internal bool CanFocus(ItemStack stack) => rules.Values.Any(group => group.Any(rule => rule.Matches(stack.Collectible)));

    internal DestinationDefinition? Match(TransplanarState state, IReadOnlyList<ItemStack> stacks) =>
        state.Ready && state.Link == null ? MatchRecipe(stacks) : null;

    internal DestinationDefinition? MatchRecipe(IReadOnlyList<ItemStack> stacks)
    {
        if (stacks.Count != TransplanarState.ChannelCount || stacks.Any(stack => stack.StackSize != 1))
            return null;
        DestinationDefinition? matched = null;
        foreach (var definition in definitions.Values)
        {
            if (Describe(stacks, definition) == null) continue;
            if (matched != null) return null;
            matched = definition;
        }
        return matched;
    }

    internal List<FocusItem>? Describe(IReadOnlyList<ItemStack> stacks, DestinationDefinition definition)
    {
        if (stacks.Any(stack => stack.StackSize != 1 || stack.Collectible?.Code == null)) return null;
        var assignment = FocusAssignment.Match(stacks.Count, definition.Focus,
            (index, category) => rules[category].Any(rule => rule.Matches(stacks[index].Collectible)));
        return assignment?.Select((category, i) => new FocusItem(stacks[i].Collectible.Code.ToString(), category)).ToList();
    }

    private T Read<T>(string name) =>
        JsonSerializer.Deserialize<T>(api.Assets.Get(new AssetLocation("retrotale", $"config/{name}.json")).ToText(), JsonOptions)
        ?? throw new InvalidOperationException($"Empty RetroTale configuration: {name}.");

    private sealed record TravelRules(int[] WarningSeconds, bool RetainInventoryExceptVoidFall);

    private sealed record FocusRule(string Code, string Class)
    {
        private readonly Regex pattern = new(
            @"\A" + Regex.Escape(Code).Replace(@"\*", ".*", StringComparison.Ordinal) + @"\z",
            RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

        internal bool Matches(CollectibleObject collectible) =>
            (Class == "block" ? collectible is Block : collectible is Item) &&
            pattern.IsMatch(collectible.Code.ToString());
    }
}
