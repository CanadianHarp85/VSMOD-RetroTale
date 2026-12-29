using System;

namespace RetroTale.Core;

public static class VisitCountdown
{
    public const long DurationMilliseconds = 11 * 60_000L;

    public static long LinkDeadline(long savedDeadline, long now) =>
        savedDeadline == 0 ? now + DurationMilliseconds : savedDeadline;

    public static long Remaining(long deadline, long now) => deadline <= now ? 0 :
        now < 0 && deadline > long.MaxValue + now ? long.MaxValue : deadline - now;

    public static string Display(long milliseconds)
    {
        milliseconds = Math.Max(0, milliseconds);
        long seconds = milliseconds / 1000 + (milliseconds % 1000 == 0 ? 0 : 1);
        return $"{seconds / 60}:{seconds % 60:00}";
    }

    // Mark all crossed thresholds, but only show the most urgent after a late join.
    public static (int Mask, int Notice) Warnings(long remaining, int mask)
        => Warnings(remaining, mask, VisitRules.WarningThresholds);

    public static (int Mask, int Notice) Warnings(long remaining, int mask, ReadOnlySpan<int> thresholds)
    {
        if (remaining <= 0) return (mask, 0);
        int notice = 0;
        for (int i = 0; i < thresholds.Length && i < 32; i++)
        {
            int bit = 1 << i;
            if ((mask & bit) != 0 || thresholds[i] <= 0 || remaining > thresholds[i] * 1000L) continue;
            mask |= bit;
            if (notice == 0 || thresholds[i] < notice) notice = thresholds[i];
        }
        return (mask, notice);
    }
}
