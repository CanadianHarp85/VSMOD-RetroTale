namespace RetroTale.Core;

[Flags]
public enum ShrineGift { None = 0, Eternity = 1, Time = 2 }
public enum ShrineSpear { None, Stability, Instability }
public enum ShrineRefusal { None, AlreadyGranted, CoolingDown, WrongOffering }

public static class ShrineRules
{
    public const long CooldownMs = 20 * 60 * 1000;

    public static ShrineRefusal Check(ShrineGift owned, ShrineGift requested, bool correctOffering, long readyAt, long now) =>
        (owned & requested) != 0 ? ShrineRefusal.AlreadyGranted :
        readyAt > now ? ShrineRefusal.CoolingDown :
        !correctOffering ? ShrineRefusal.WrongOffering : ShrineRefusal.None;

    public static int Multiplier(ShrineGift owned, bool rust, bool resolute, ShrineSpear spear)
    {
        int modifier = 1;
        if (rust && (owned & ShrineGift.Eternity) != 0)
            modifier *= spear == ShrineSpear.Stability ? 3 : 2;
        if (resolute && (owned & ShrineGift.Time) != 0)
            modifier *= spear == ShrineSpear.Instability ? 3 : 2;
        return modifier;
    }
}
