using System.Diagnostics;
using ProtoBuf;
using RetroTale.Core;
using Vintagestory.API.Client;

namespace RetroTale;

[ProtoContract]
public sealed class CountdownPacket
{
    [ProtoMember(1)] public long DeadlineUnixMs { get; set; }
    [ProtoMember(2)] public long ServerUnixMs { get; set; }
}

internal sealed class CountdownHud : HudElement
{
    private long remaining;
    private long receivedAt;
    private string? shown;

    public CountdownHud(ICoreClientAPI api) : base(api)
    {
        var box = ElementBounds.Fixed(0, 24, 262, 36).WithAlignment(EnumDialogArea.CenterTop);
        var font = CairoFont.WhiteSmallText();
        SingleComposer = api.Gui.CreateCompo("retrotale-countdown", box)
            .AddShadedDialogBG(ElementBounds.Fixed(0, 0, 262, 36), false)
            .AddDynamicText("", font, ElementBounds.Fixed(12, 8, 238, 24), "remaining")
            .Compose();
    }

    public void Update(CountdownPacket packet)
    {
        if (packet.DeadlineUnixMs == 0)
        {
            TryClose();
            shown = null;
            return;
        }
        remaining = VisitCountdown.Remaining(packet.DeadlineUnixMs, packet.ServerUnixMs);
        receivedAt = Stopwatch.GetTimestamp();
        if (!IsOpened()) TryOpen(false);
    }

    public override void OnRenderGUI(float deltaTime)
    {
        var text = "Forgotten Township  " +
            VisitCountdown.Display(remaining - (long)Stopwatch.GetElapsedTime(receivedAt).TotalMilliseconds);
        if (shown != text)
        {
            SingleComposer.GetDynamicText("remaining").SetNewText(text);
            shown = text;
        }
        base.OnRenderGUI(deltaTime);
    }

    public override bool ShouldReceiveKeyboardEvents() => false;
    public override bool ShouldReceiveMouseEvents() => false;
}
