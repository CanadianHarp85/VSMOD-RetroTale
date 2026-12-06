namespace RetroTale.Core;

public sealed class MateraInfusion
{
    public const int Capacity = 500;
    public const int RequiredCategories = 5;
    private readonly int[] reserves = new int[TransplanarState.MateraCategories.Count];

    public IReadOnlyList<int> Reserves => reserves;
    public int Started => reserves.Count(n => n > 0);
    public int Completed => reserves.Count(n => n == Capacity);
    public bool Finished => Completed == RequiredCategories;

    public bool CanFill(int category) => category >= 0 && category < reserves.Length &&
        !Finished && reserves[category] < Capacity &&
        (reserves[category] > 0 || Started < RequiredCategories);

    public int Available(int category) => CanFill(category) ? Capacity - reserves[category] : 0;

    public int Contribute(int category, int offered)
    {
        int used = Math.Min(Math.Max(0, offered), Available(category));
        if (used > 0) reserves[category] += used;
        return used;
    }

    public static MateraInfusion Restore(IReadOnlyList<int> saved)
    {
        var result = new MateraInfusion();
        for (int i = 0; i < Math.Min(saved.Count, result.reserves.Length); i++)
            result.Contribute(i, saved[i]);
        return result;
    }
}
