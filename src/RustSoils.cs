using Vintagestory.API.Common;

namespace RetroTale;

internal static class RustSoils
{
    internal static int[] Resolve(IWorldAccessor world) => new[]
    {
        "game:soil-verylow-none", "game:rammed-light-plain", "game:packeddirt-trampledearth", "game:packeddirt"
    }.Concat(Enumerable.Range(0, 11).Select(coverage => $"game:devastatedsoil-{coverage}"))
        .Select(code => world.GetBlock(new AssetLocation(code))?.Id ??
            throw new InvalidOperationException($"Missing rust soil block {code}."))
        .ToArray();
}
