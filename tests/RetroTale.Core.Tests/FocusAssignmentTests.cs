using RetroTale.Core;
using Xunit;

public class FocusAssignmentTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FlexibleItemDoesNotTakeTheOnlySlotForARestrictedItem(bool reverseRecipe, bool reverseItems)
    {
        var recipe = reverseRecipe
            ? new Dictionary<string, int> { ["clear"] = 1, ["quartz"] = 1 }
            : new Dictionary<string, int> { ["quartz"] = 1, ["clear"] = 1 };
        int flexible = reverseItems ? 1 : 0;
        var assigned = FocusAssignment.Match(2, recipe, (i, category) => i == flexible || category == "quartz");
        Assert.NotNull(assigned);
        Assert.Equal("clear", assigned[flexible]);
        Assert.Equal("quartz", assigned[1-flexible]);
    }

    [Fact]
    public void AnItemCannotSatisfyTwoRecipeSlots() =>
        Assert.Null(FocusAssignment.Match(2, new Dictionary<string, int> { ["a"] = 1, ["b"] = 1 },
            (i, _) => i == 0));

    [Fact]
    public void ACategoryCanRequireMultipleItems()
    {
        var assigned = FocusAssignment.Match(3, new Dictionary<string, int> { ["a"] = 2, ["b"] = 1 },
            (i, category) => i == 0 || category == "a");
        Assert.Equal(new[] { "b", "a", "a" }, assigned);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 1)]
    [InlineData(2, 3)]
    [InlineData(1, -1)]
    [InlineData(17, 17)]
    public void InvalidCountsAreRejectedBeforeAskingAboutItems(int count, int required) =>
        Assert.Null(FocusAssignment.Match(count, new Dictionary<string, int> { ["a"] = required },
            (_, _) => throw new Exception("Invalid recipes must not inspect items.")));
}
