using ProtoBuf;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;

namespace RetroTale;

[ProtoContract]
public sealed class ClocheLightPacket
{
    [ProtoMember(1)] public int X { get; set; }
    [ProtoMember(2)] public int Y { get; set; }
    [ProtoMember(3)] public int Z { get; set; }
    [ProtoMember(4)] public int Dimension { get; set; }
    [ProtoMember(5)] public int Tint { get; set; }
}

internal sealed class ClocheLights : IDisposable
{
    private readonly ICoreClientAPI api;
    private readonly long timer;
    private readonly Dictionary<(int X, int Y, int Z, int Dimension), Light> lights = new();

    internal ClocheLights(ICoreClientAPI api)
    {
        this.api = api;
        timer = api.Event.RegisterGameTickListener(_ => RemoveExpired(), 100);
        api.Event.LeaveWorld += Clear;
    }

    internal void Refresh(ClocheLightPacket packet)
    {
        if (api.World.Player?.Entity?.Pos.Dimension != packet.Dimension) return;
        var key = (packet.X, packet.Y, packet.Z, packet.Dimension);
        if (!lights.TryGetValue(key, out var light))
        {
            var color = new Vec3f((packet.Tint >> 16 & 255) + 12, (packet.Tint >> 8 & 255) + 12,
                (packet.Tint & 255) + 12).Normalize().Mul(5);
            // The renderer transforms point lights in dimension-packed world coordinates.
            var anchor = new BlockPos(packet.X, packet.Y, packet.Z, packet.Dimension);
            light = new Light(new Vec3d(packet.X + 1, anchor.InternalY + 1.25, packet.Z + 1), color);
            lights.Add(key, light);
            api.Render.AddPointLight(light);
        }
        light.Expires = api.ElapsedMilliseconds + 700;
    }

    private void RemoveExpired()
    {
        var dimension = api.World.Player?.Entity?.Pos.Dimension;
        long now = api.ElapsedMilliseconds;
        foreach (var (key, light) in lights.Where(entry =>
                     entry.Key.Dimension != dimension || entry.Value.Expires <= now).ToArray())
        {
            api.Render.RemovePointLight(light);
            lights.Remove(key);
        }
    }

    private void Clear()
    {
        foreach (var light in lights.Values) api.Render.RemovePointLight(light);
        lights.Clear();
    }

    public void Dispose()
    {
        api.Event.LeaveWorld -= Clear;
        api.Event.UnregisterGameTickListener(timer);
        Clear();
    }

    private sealed class Light(Vec3d pos, Vec3f color) : IPointLight
    {
        public Vec3d Pos { get; } = pos;
        public Vec3f Color { get; } = color;
        public long Expires { get; set; }
    }
}
