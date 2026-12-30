using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace RetroTale;

/// <summary>Counts shattered Viore. Somewhere between 30 and 70 of them the Crysomar comes.</summary>
public sealed class VioreGrief : ModSystem
{
    private const string Key = "retrotale-viore-shattered";
    private ICoreServerAPI api = null!;
    private int broken;
    private int limit;

    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Server;

    public override void StartServerSide(ICoreServerAPI sapi)
    {
        api = sapi;
        api.Event.SaveGameLoaded += () =>
        {
            var saved = api.WorldManager.SaveGame.GetData(Key);
            broken = saved is { Length: 8 } ? BitConverter.ToInt32(saved, 0) : 0;
            limit = saved is { Length: 8 } ? BitConverter.ToInt32(saved, 4) : 0;
        };
        api.Event.GameWorldSave += () =>
            api.WorldManager.SaveGame.StoreData(Key, [.. BitConverter.GetBytes(broken), .. BitConverter.GetBytes(limit)]);
    }

    /// <summary>Returns the Crysomar when this one was the last straw.</summary>
    internal Entity? Shatter(Vec3d where, int dimension)
    {
        if (limit is < 30 or > 70) limit = api.World.Rand.Next(30, 71);
        if (++broken < limit || api.World.GetEntityType(new AssetLocation("retrotale:crysomar")) is not { } type) return null;
        var site = new BlockPos((int)where.X, (int)where.Y, (int)where.Z, dimension);
        var home = new DiscSpawns(api, _ => null);
        // It needs six blocks of headroom, so look around before giving up. Until it fits, the next Viore tries again.
        for (int i = 0; i < 40; i++)
        {
            var near = site.AddCopy(api.World.Rand.Next(-6 - i / 4, 7 + i / 4), 0, api.World.Rand.Next(-6 - i / 4, 7 + i / 4));
            if (home.FindFloor(near, type) is not { } floor || Math.Abs(floor.Y - site.Y) > 12) continue;
            broken = limit = 0;
            var giant = DiscSpawns.Spawn(api.World, type, floor);
            api.World.PlaySoundAt(new AssetLocation("game:sounds/creature/shiver/shock"), giant, null, false, 64, 1.4f);
            return giant;
        }
        return null;
    }
}

/// <summary>A small living crystal. An empty hand picks it up.</summary>
public sealed class EntityViore : EntityAgent
{
    public override byte[]? LightHsv { get; set; } = [34, 3, 6];

    public override void OnInteract(EntityAgent byEntity, ItemSlot slot, Vec3d hitPosition, EnumInteractMode mode)
    {
        if (mode != EnumInteractMode.Interact || !Alive || byEntity is not EntityPlayer { Player: { } player } ||
            !slot.Empty && slot.Itemstack.Collectible.Code.ToString() != "retrotale:viore")
        {
            base.OnInteract(byEntity, slot, hitPosition, mode);
            return;
        }
        if (World.Side != EnumAppSide.Server || World.GetItem(new AssetLocation("retrotale:viore")) is not { } item) return;
        var stack = new ItemStack(item);
        if (!player.InventoryManager.TryGiveItemstack(stack, true)) return;
        World.PlaySoundAt(new AssetLocation("game:sounds/player/collect"), this, null, true, 12);
        Die(EnumDespawnReason.PickedUp);
    }
}

/// <summary>A Viore in flight. Whatever it hits, it shatters.</summary>
public sealed class EntityThrownViore : EntityThrownStone
{
    private bool shattered;

    public override void Initialize(EntityProperties properties, ICoreAPI api, long chunk)
    {
        base.Initialize(properties, api, chunk);
        HorizontalImpactBreakChance = VerticalImpactBreakChance = 1;
        NonCollectible = true;
    }

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side == EnumAppSide.Server && Alive && Collided) Die();
    }

    public override void Die(EnumDespawnReason reason = EnumDespawnReason.Death, DamageSource? damage = null)
    {
        if (World.Side == EnumAppSide.Server && !shattered && reason == EnumDespawnReason.Death)
        {
            shattered = true;
            World.PlaySoundAt(new AssetLocation("game:sounds/block/glass"), this, null, true, 24);
            if (World.GetItem(new AssetLocation("game:clearquartz")) is { } quartz)
                World.SpawnItemEntity(new ItemStack(quartz), Pos.XYZ);
            Api.ModLoader.GetModSystem<VioreGrief>()?.Shatter(Pos.XYZ, Pos.Dimension);
        }
        base.Die(reason, damage);
    }
}

/// <summary>A hermit crab in a lump of ore. It likes company, at a distance of three blocks.</summary>
public sealed class EntityOrelet : EntityAgent
{
    private const float Gap = 3;
    private bool shy;

    public override void OnGameTick(float dt)
    {
        Senses.Rest(this);
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server || !Alive) return;
        var player = Senses.Player(this, 6.5f, 4);
        if (player == null)
        {
            if (shy) Senses.Animate(this, "walk", false);
            shy = false;
            return;
        }
        if (!shy) GetBehavior<EntityBehaviorTaskAI>()?.TaskManager.StopTasks();
        shy = true;
        double dx = Pos.X - player.Pos.X, dz = Pos.Z - player.Pos.Z, distance = Math.Sqrt(dx * dx + dz * dz);
        if (distance < .1) dx = distance = 1;
        bool back = distance < Gap, closer = distance > Gap + 1.2;
        Senses.Animate(this, "walk", back || closer);
        if (back) Senses.Walk(this, Pos.XYZ.AddCopy(dx / distance * 3, 0, dz / distance * 3), distance < 2 ? .05 : .034);
        else if (closer) Senses.Walk(this, player.Pos.XYZ, .018);
        else Pos.Yaw = (float)Math.Atan2(-dx, -dz);
    }
}

/// <summary>A living rockfall. It hardly turns, and lifts stones with its mind to throw them.</summary>
public sealed class EntityGeomonger : EntityAgent
{
    private const float TurnPerSecond = .22f;
    private float volley = 3;
    private float boulder = 20;
    private float lift;
    private int stones;
    private bool heavy;
    private Entity? target;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server || !Alive) return;
        boulder -= dt;
        volley -= dt;
        if (target is { Alive: true } foe && foe.Pos.Dimension == Pos.Dimension && foe.Pos.SquareDistanceTo(Pos) < 34 * 34)
        {
            float turn = GameMath.AngleRadDistance(Pos.Yaw, (float)Math.Atan2(foe.Pos.X - Pos.X, foe.Pos.Z - Pos.Z));
            Pos.Yaw += Math.Clamp(turn, -TurnPerSecond * dt, TurnPerSecond * dt);
        }
        if (lift > 0)
        {
            lift -= dt;
            Levitate();
            if (lift <= 0) Throw();
            return;
        }
        if (volley > 0) return;
        volley = 1;
        target = Senses.Player(this, 26, 14) ?? World.GetNearestEntity(Pos.XYZ, 14, 8, entity => entity.Alive &&
            entity.Pos.Dimension == Pos.Dimension && entity.Code.Domain == "retrotale" &&
            (entity.Code.Path == "gelorid" || entity.Code.Path.StartsWith("orelet", StringComparison.Ordinal)));
        if (target == null || !ResoluteGuardians.ClearLine(this, target)) return;
        heavy = boulder <= 0;
        stones = heavy ? 1 : World.Rand.Next(1, 4);
        lift = heavy ? 1.8f : .9f;
        AnimManager.StartAnimation(heavy ? "heave" : "attack");
        World.PlaySoundAt(new AssetLocation("game:sounds/effect/tempstab-drain"), this, null, true, 24, heavy ? .9f : .4f);
    }

    /// <summary>Stones hang above it, spread sideways, before they fly.</summary>
    private Vec3d Hand(int index)
    {
        double side = heavy ? 0 : (index - (stones - 1) / 2.0) * 1.3;
        return Pos.XYZ.AddCopy(Math.Cos(Pos.Yaw) * side, SelectionBox.Y2 + (heavy ? 1.3 : .7), -Math.Sin(Pos.Yaw) * side);
    }

    private void Levitate()
    {
        for (int i = 0; i < stones; i++)
        {
            var at = Hand(i);
            double size = heavy ? .5 : .14;
            World.SpawnParticles(heavy ? 7 : 2, ColorUtil.ToRgba(210, 74, 70, 76), at.AddCopy(-size, -size, -size), at.AddCopy(size, size, size),
                new Vec3f(-.1f, -.1f, -.1f), new Vec3f(.1f, .1f, .1f), .2f, 0, heavy ? 1.6f : .8f, EnumParticleModel.Cube);
        }
    }

    private void Throw()
    {
        volley = 2.6f + World.Rand.NextSingle() * 2;
        if (heavy) boulder = 60;
        if (target is not { Alive: true } foe) return;
        var type = World.GetEntityType(new AssetLocation(heavy ? "retrotale:geoboulder" : "game:thrownstone-basalt"));
        if (type == null) return;
        for (int i = 0; i < stones; i++)
        {
            if (World.ClassRegistry.CreateEntity(type) is not EntityThrownStone rock) return;
            var from = Hand(i);
            var way = foe.Pos.XYZ.AddCopy(0, foe.LocalEyePos.Y * .8, 0).Add(foe.Pos.Motion.X * 9, 0, foe.Pos.Motion.Z * 9) - from;
            double distance = way.Length(), speed = Math.Clamp(distance / 28, .3, .8);
            way.Normalize().Mul(speed);
            way.Y += .009 * distance / speed * .5;
            rock.FiredBy = this;
            // A drifter's thrown stone does 1 damage. The boulder does three times that.
            rock.Damage = heavy ? 3 : 1;
            rock.ProjectileStack = new ItemStack(World.GetItem(new AssetLocation("game:stone-basalt")));
            rock.NonCollectible = true;
            if (heavy)
            {
                rock.HorizontalImpactBreakChance = rock.VerticalImpactBreakChance = 1;
                rock.ImpactParticleCount = 50;
                rock.ImpactParticleSize = 2.4f;
            }
            rock.Pos.SetPos(from);
            rock.Pos.Dimension = Pos.Dimension;
            rock.Pos.Motion.Set(way);
            World.SpawnPriorityEntity(rock);
        }
        World.PlaySoundAt(new AssetLocation("game:sounds/player/throw"), this, null, true, 24, 1);
    }
}

/// <summary>A Viore the size of a house, and very angry. Its melee is a task; this class adds the crystal line and the hoard it drops.</summary>
public sealed class EntityCrysomar : EntityAgent
{
    private static readonly (string Code, int Weight)[] Hoard = [("clearquartz", 26), ("amethyst", 18), ("rosequartz", 17), ("smokyquartz", 17),
        ("ore-fluorite", 8), ("ore-lapislazuli", 6), ("gem-olivine_peridot-rough", 5), ("gem-emerald-rough", 2), ("gem-diamond-rough", 1)];
    private float cooldown = 4;

    public override byte[]? LightHsv { get; set; } = [34, 4, 16];

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server || !Alive) return;
        cooldown -= dt;
        if (cooldown > 0) return;
        cooldown = .5f;
        if (Senses.Player(this, 11) is not { } target || !OnGround) return;
        Pos.Yaw = (float)Math.Atan2(target.Pos.X - Pos.X, target.Pos.Z - Pos.Z);
        AnimManager.StartAnimation("line");
        CrystalGrowth.Line(this, 6);
        cooldown = 7;
    }

    public override ItemStack[]? GetDrops(IWorldAccessor world, BlockPos pos, IPlayer? byPlayer)
    {
        var counts = new int[Hoard.Length];
        for (int left = world.Rand.Next(100, 251); left > 0; left--)
        {
            int roll = world.Rand.Next(Hoard.Sum(gem => gem.Weight)), pick = 0;
            while ((roll -= Hoard[pick].Weight) >= 0) pick++;
            counts[pick]++;
        }
        var gems = Hoard.Select((gem, i) => (Item: world.GetItem(new AssetLocation("game", gem.Code)), Count: counts[i]))
            .Where(gem => gem.Item != null && gem.Count > 0).Select(gem => new ItemStack(gem.Item, gem.Count));
        return [.. gems, .. base.GetDrops(world, pos, byPlayer) ?? []];
    }
}

/// <summary>One block of a crystal line. It rises, glows and hurts whatever touches it, then crumbles after four seconds.</summary>
public sealed class CrystalGrowth : Entity
{
    internal const int Length = 9;
    private const float Life = 4;
    private float age;
    private float pulse;
    private float damage;
    private Entity? grower;
    private HashSet<long> struck = [];

    public override bool StoreWithChunk => false;
    public override bool IsInteractable => false;
    public override byte[]? LightHsv { get; set; } = [34, 4, 14];

    /// <summary>Grows a straight line out of the ground ahead of somebody. It follows steps of one block and stops at walls and drops.</summary>
    internal static int Line(Entity grower, float damage)
    {
        var world = grower.World;
        if (world.GetEntityType(new AssetLocation("retrotale:crystalgrowth")) is not { } type) return 0;
        var blocks = world.BlockAccessor;
        var struck = new HashSet<long>();
        double sin = Math.Sin(grower.Pos.Yaw), cos = Math.Cos(grower.Pos.Yaw);
        int y = (int)Math.Floor(grower.Pos.Y + .1), grown = 0;
        bool Solid(BlockPos at) => blocks.GetBlock(at) is var block && block.GetCollisionBoxes(blocks, at) is { Length: > 0 } boxes && boxes.Max(box => box.Y2) > .4;
        double start = grower.SelectionBox.XSize / 2;
        for (int i = 1; i <= Length; i++)
        {
            double x = grower.Pos.X + sin * (start + i - .3), z = grower.Pos.Z + cos * (start + i - .3);
            var at = new BlockPos((int)Math.Floor(x), y, (int)Math.Floor(z), grower.Pos.Dimension);
            if (Solid(at)) at.Y++;
            else if (!Solid(at.DownCopy())) at.Y--;
            if (Solid(at) || !Solid(at.DownCopy()) || blocks.GetBlock(at, BlockLayersAccess.Fluid).Id != 0) break;
            y = at.Y;
            if (world.ClassRegistry.CreateEntity(type) is not CrystalGrowth crystal) break;
            crystal.grower = grower;
            crystal.damage = damage;
            crystal.struck = struck;
            crystal.Pos.SetPos(x, y, z);
            crystal.Pos.Dimension = grower.Pos.Dimension;
            crystal.Pos.Yaw = i * 1.9f;
            world.SpawnEntity(crystal);
            grown++;
        }
        if (grown > 0) world.PlaySoundAt(new AssetLocation("game:sounds/block/glass"), grower, null, true, 32, 1);
        return grown;
    }

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server || !Alive) return;
        age += dt;
        if (age > Life)
        {
            Die(EnumDespawnReason.Expire);
            return;
        }
        pulse -= dt;
        if (pulse > 0) return;
        pulse = .1f;
        foreach (var victim in World.GetEntitiesAround(Pos.XYZ, 5, 7, entity => entity is EntityAgent { Alive: true } && entity != grower &&
            entity.Pos.Dimension == Pos.Dimension && !struck.Contains(entity.EntityId) && Touches(entity)))
        {
            struck.Add(victim.EntityId);
            victim.ReceiveDamage(new DamageSource { Source = grower is EntityPlayer ? EnumDamageSource.Player : EnumDamageSource.Entity,
                SourceEntity = grower ?? this, CauseEntity = grower, Type = EnumDamageType.PiercingAttack, DamageTier = 3 }, damage);
        }
    }

    private bool Touches(Entity entity)
    {
        double half = .5 + entity.CollisionBox.XSize / 2;
        return Math.Abs(entity.Pos.X - Pos.X) < half && Math.Abs(entity.Pos.Z - Pos.Z) < half &&
            entity.Pos.Y < Pos.Y + 1.1 && entity.Pos.Y + entity.CollisionBox.Y2 > Pos.Y;
    }
}
