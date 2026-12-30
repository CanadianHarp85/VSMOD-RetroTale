using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace RetroTale;

/// <summary>Temporal gears melted in a Vulcan Bloomery. The only thing it can be forged into is a Bolt of Lightning.</summary>
public sealed class MoltenTempest : ItemIngot, IAnvilWorkable
{
    internal static readonly AssetLocation Metal = new("retrotale", "ingot-moltentempest");
    internal const float PourHeat = 1500, Hardened = PourHeat - 15;

    // An ingot mold gives up its metal below three tenths of the melting point. This makes that 15 degrees under the bloomery's heat.
    public override float GetMeltingPoint(IWorldAccessor world, ISlotProvider cookingSlotsProvider, ItemSlot inputSlot) => Hardened / .3f;

    // The game's ingots look for their work item among its own metals.
    public new ItemStack? TryPlaceOn(ItemStack stack, BlockEntityAnvil anvil)
    {
        if (anvil.WorkItemStack != null || !CanWork(stack)) return null;
        var work = new ItemStack(api.World.GetItem(new AssetLocation("retrotale", "workitem-moltentempest")));
        work.Collectible.SetTemperature(api.World, work, stack.Collectible.GetTemperature(api.World, stack));
        CreateVoxelsFromIngot(api, ref anvil.Voxels);
        return work;
    }
}

/// <summary>A thrown Bolt of Lightning. The first thing it hits is struck from above, and so is everything close by, but nothing is ever set on fire.</summary>
public sealed class EntityLightningBolt : EntityProjectile
{
    private const string StrikeKey = "retrotaleStrike";
    internal const double Radius = 3;
    internal const float StrikeDamage = 10;
    private bool shown;

    public override void Initialize(EntityProperties properties, ICoreAPI api, long chunk)
    {
        base.Initialize(properties, api, chunk);
        // A bolt that already lay there when the player came near stays quiet.
        shown = WatchedAttributes.HasAttribute(StrikeKey);
    }

    protected override void ImpactOnEntity(Entity target)
    {
        var at = target.Pos.XYZ;
        base.ImpactOnEntity(target);
        Strike(at);
    }

    protected override void IsColliding(EntityPos pos, double impactSpeed)
    {
        bool before = beforeCollided;
        base.IsColliding(pos, impactSpeed);
        if (!before && beforeCollided && impactSpeed >= .07) Strike(pos.XYZ);
    }

    private void Strike(Vec3d at)
    {
        if (World.Side != EnumAppSide.Server || WatchedAttributes.HasAttribute(StrikeKey)) return;
        var strike = new TreeAttribute();
        strike.SetDouble("x", at.X);
        strike.SetDouble("y", at.Y);
        strike.SetDouble("z", at.Z);
        WatchedAttributes[StrikeKey] = strike;
        WatchedAttributes.MarkPathDirty(StrikeKey);
        int dimension = Pos.Dimension;
        foreach (var near in World.GetEntitiesAround(at, (float)Radius + 1, (float)Radius + 1,
            entity => entity is EntityAgent { Alive: true } && entity != FiredBy && entity.IsInteractable && entity.Pos.Dimension == dimension))
        {
            if (near.Pos.XYZ.SquareDistanceTo(at) > Radius * Radius || !CanDealDamage(near)) continue;
            near.ReceiveDamage(new DamageSource
            {
                Source = FiredBy is EntityPlayer ? EnumDamageSource.Player : EnumDamageSource.Entity, SourceEntity = this, CauseEntity = FiredBy,
                Type = EnumDamageType.Electricity, DamageTier = 3, IgnoreInvFrames = true
            }, StrikeDamage);
        }
    }

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (shown || Api is not ICoreClientAPI capi || WatchedAttributes.GetTreeAttribute(StrikeKey) is not { } strike) return;
        shown = true;
        Flash(capi, new Vec3d(strike.GetDouble("x"), strike.GetDouble("y"), strike.GetDouble("z")), Pos.Dimension);
    }

    /// <summary>
    /// Only draws the lightning. The game's own strike runs on the server, starts fires and always lands on the highest block,
    /// so this one stays on the client and ends where the bolt did, in discs too.
    /// </summary>
    private static void Flash(ICoreClientAPI capi, Vec3d at, int dimension)
    {
        if (capi.World.Player.Entity.Pos.Dimension != dimension ||
            capi.ModLoader.GetModSystem<WeatherSystemClient>() is not { simLightning: { } lightning } weather) return;
        var flash = new LightningFlash(weather, capi, null, at);
        // Other dimensions are drawn far above the world. The bolt is laid out at its height there and then lifted into place.
        double lift = dimension * (double)BlockPos.DimensionBoundary;
        flash.origin.Y = at.Y - lift;
        flash.ClientInit();
        lightning.lightningFlashes.Add(flash);
        flash.origin.Y += lift;
        foreach (var light in flash.pointLights) light.Pos.Y += lift;
    }
}
