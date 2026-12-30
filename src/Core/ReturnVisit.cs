namespace RetroTale.Core;

public enum ReturnReason { Pad, Expiry, Death, Instability, Sanzu, Avaloy, ForcedClose }

public sealed record ReturnLanding(int X, int Y, int Z, int Dimension)
{
    public double CenterX => X + .5;
    public double CenterZ => Z + .5;
}

public sealed record ReturnVisit(int X, int Y, int Z, int Dimension, long Deadline, int Warnings = 0,
    bool RespawnPending = false, ReturnReason? PendingReason = null, ReturnLanding? Requested = null, System.Guid? LinkId = null, long? InstabilityAt = null)
{
    public const int LandingRadius = 8;

    public ReturnReason? Due(long now) => PendingReason ??
        (RespawnPending ? ReturnReason.Death : InstabilityAt is long due
            ? now >= due ? ReturnReason.Instability : null
            : now >= Deadline ? ReturnReason.Expiry : null);

    /// <summary>The place threw the visitor out, rather than the visitor leaving on their own.</summary>
    public static bool ThrownOut(ReturnReason reason) =>
        reason is ReturnReason.Expiry or ReturnReason.Instability or ReturnReason.ForcedClose;

    public ReturnVisit Begin(ReturnReason reason) => this with { PendingReason = PendingReason ?? reason };

    public bool RequiresWear(System.Guid link, long now) => LinkId == link && Due(now) == ReturnReason.Expiry;

    public bool OnPlatform(int x, int z) => LinkId != null
        ? (long)x - X is 0 or 1 && (long)z - Z is 0 or 1
        : x == X && z == Z;

    public bool Allows(ReturnLanding landing) =>
        Dimension == 0 && landing.Dimension == Dimension &&
        !OnPlatform(landing.X, landing.Z) &&
        System.Math.Abs((long)landing.X - X) <= LandingRadius &&
        System.Math.Abs((long)landing.Z - Z) <= LandingRadius &&
        System.Math.Abs((long)landing.Y - Y - 1) <= LandingRadius;

    public bool ConfirmsArrival(int dimension, double x, double y, double z, bool teleporting) =>
        !teleporting && Requested is { } target && Allows(target) && target.Dimension == dimension &&
        System.Math.Abs(x - target.CenterX) <= .5 && System.Math.Abs(y - target.Y) <= .75 &&
        System.Math.Abs(z - target.CenterZ) <= .5;
}
