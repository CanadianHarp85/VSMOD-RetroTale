using System;

namespace RetroTale.Core;

public static class VisitCountdown
{
    public const long DurationMilliseconds = 11 * 60_000L;

    public static long LinkDeadline(long savedDeadline, long now) =>
        savedDeadline == 0 ? now + DurationMilliseconds : savedDeadline;

    public static long Remaining(long deadline, long now) => Math.Max(0, deadline - now);

    public static string Display(long milliseconds)
    {
        long seconds = (Math.Max(0, milliseconds) + 999) / 1000;
        return $"{seconds / 60}:{seconds % 60:00}";
    }

    // Mark all crossed thresholds, but only show the most urgent after a late join.
    public static (int Mask, int Notice) Warnings(long remaining, int mask)
        => Warnings(remaining, mask, VisitRules.WarningThresholds);

    public static (int Mask, int Notice) Warnings(long remaining, int mask, ReadOnlySpan<int> thresholds)
    {
        if (remaining <= 0) return (mask, 0);
        int notice = 0;
        for (int i = 0; i < thresholds.Length; i++)
        {
            int bit = 1 << i;
            if ((mask & bit) != 0 || remaining > thresholds[i] * 1000L) continue;
            mask |= bit;
            notice = thresholds[i];
        }
        return (mask, notice);
    }
}
