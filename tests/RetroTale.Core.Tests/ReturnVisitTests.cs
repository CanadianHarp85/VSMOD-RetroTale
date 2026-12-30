using System.Text.Json;
using RetroTale.Core;
using Xunit;

public class ReturnVisitTests
{
    private static readonly ReturnLanding BesideDt = new(512016, 4, 512062, 0);
    private const string OldSave = """
        {"X":512015,"Y":3,"Z":512062,"Dimension":0,"Deadline":1000,"Warnings":3}
        """;

    [Theory]
    [InlineData(ReturnReason.Expiry, true)]
    [InlineData(ReturnReason.Instability, true)]
    [InlineData(ReturnReason.ForcedClose, true)]
    [InlineData(ReturnReason.Pad, false)]
    [InlineData(ReturnReason.Sanzu, false)]
    [InlineData(ReturnReason.Avaloy, false)]
    [InlineData(ReturnReason.Death, false)]
    public void OnlyForcedReturnsCountAsThrownOut(ReturnReason reason, bool expected) =>
        Assert.Equal(expected, ReturnVisit.ThrownOut(reason));

    [Fact] public void OfflineExpiryUsesOriginalSavedDtAndRejectsDistantArrival()
    {
        var before = JsonSerializer.Deserialize<ReturnVisit>(OldSave)!;
        Assert.Null(before.Due(999));
        var afterLogout = JsonSerializer.Deserialize<ReturnVisit>(JsonSerializer.Serialize(before))!;
        Assert.Equal(ReturnReason.Expiry, afterLogout.Due(1000)!.Value);
        var pending = afterLogout.Begin(ReturnReason.Expiry) with { Requested = BesideDt };
        Assert.Equal((512015, 3, 512062, 0), (pending.X, pending.Y, pending.Z, pending.Dimension));
        Assert.False(pending.Allows(new ReturnLanding(54000, 63, 54000, 0)));
        Assert.False(pending.ConfirmsArrival(0, 54000, 63, 54000, false));
        Assert.False(pending.ConfirmsArrival(10, 512016.5, 4, 512062.5, false));
        Assert.True(pending.ConfirmsArrival(0, 512016.5, 4, 512062.5, false));
    }

    [Fact] public void InstabilityWarningPersistsAndEjectsWithoutExpiryWear()
    {
        var link = Guid.NewGuid();
        var visit = new ReturnVisit(512015, 3, 512062, 0, 1000, LinkId: link, InstabilityAt: 1200);
        var restored = JsonSerializer.Deserialize<ReturnVisit>(JsonSerializer.Serialize(visit))!;
        Assert.Null(restored.Due(1199));
        Assert.Equal(ReturnReason.Instability, restored.Due(1200));
        Assert.False(restored.RequiresWear(link, 1200));
        var landing = BesideDt with { X = 512017 };
        Assert.True((restored.Begin(ReturnReason.Instability) with { Requested = landing })
            .ConfirmsArrival(0, landing.CenterX, landing.Y, landing.CenterZ, false));
    }

    [Fact] public void RestartRestoresOutstandingRequestUntilActualArrival()
    {
        var visit = JsonSerializer.Deserialize<ReturnVisit>(OldSave)!;
        var visits = new Dictionary<string, ReturnVisit>
        {
            ["visitor"] = visit.Begin(ReturnReason.Pad) with { Requested = BesideDt }
        };
        var restored = JsonSerializer.Deserialize<Dictionary<string, ReturnVisit>>(
            JsonSerializer.SerializeToUtf8Bytes(visits))!["visitor"];
        Assert.Equal(visits["visitor"], restored);
        Assert.Equal(ReturnReason.Pad, restored.Due(1200)!.Value);
        Assert.False(restored.ConfirmsArrival(0, 512016.5, 4, 512062.5, true));
        Assert.False(restored.ConfirmsArrival(0, 512016.5, 327684, 512062.5, false));
        Assert.True(restored.ConfirmsArrival(0, 512016.5, 4, 512062.5, false));
    }

    [Fact] public void RestartRecoversLegacyPendingDeathWithoutChangingItsAnchor()
    {
        var restored = JsonSerializer.Deserialize<ReturnVisit>(OldSave.Replace(
            "\"Warnings\":3", "\"Warnings\":3,\"RespawnPending\":true"))!;
        Assert.Equal(ReturnReason.Death, restored.Due(20)!.Value);
        Assert.False(restored.Allows(new ReturnLanding(512015, 4, 512062, 0)));
        Assert.True(restored.Allows(BesideDt));
        Assert.False(restored.ConfirmsArrival(0, 512016.5, 4, 512062.5, false));
    }
}
