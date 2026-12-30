using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace RetroTale;

/// <summary>Creatures with a retrotaleDiet eat what they kill: they heal, and the kill disappears instead of leaving a body.</summary>
public sealed class Predation : ModSystem
{
    public override void StartServerSide(ICoreServerAPI api) => api.Event.OnEntityDeath += (victim, damage) =>
    {
        if (damage?.GetCauseEntity() is not EntityAgent { Alive: true } eater || victim is EntityPlayer ||
            eater.Properties.Attributes?["retrotaleDiet"].AsArray<string>() is not { } diet ||
            !diet.Any(prey => WildcardUtil.Match(prey, victim.Code.Path))) return;
        if (eater.GetBehavior<EntityBehaviorHealth>() is { } health)
            health.Health = Math.Min(health.MaxHealth, health.Health + 5);
        api.World.PlaySoundAt(new AssetLocation("game:sounds/player/messycraft"), eater, null, true, 12, .6f);
        api.Event.RegisterCallback(_ =>
        {
            if (victim.State != EnumEntityState.Despawned) victim.Die(EnumDespawnReason.Removed);
        }, 1400);
    };
}

internal static class Senses
{
    internal static EntityPlayer? Player(Entity self, float range, float height = 8) => self.World.GetNearestEntity(self.Pos.XYZ, range, height,
        entity => IsHuntable(entity, self.Pos.Dimension)) as EntityPlayer;

    internal static bool IsHuntable(Entity entity, int dimension) =>
        entity is EntityPlayer { Alive: true, Teleporting: false } player && player.Pos.Dimension == dimension &&
        player.Player?.WorldData.CurrentGameMode is EnumGameMode.Survival or EnumGameMode.Guest;

    /// <summary>Whether a player has this creature in view: within the view cone and with nothing solid between them.</summary>
    internal static bool Watches(EntityPlayer player, Entity self)
    {
        var way = self.Pos.XYZ.AddCopy(0, self.SelectionBox.Y2 * .6, 0) - player.Pos.XYZ.AddCopy(0, player.LocalEyePos.Y, 0);
        double length = way.Length();
        if (length < .5) return true;
        var view = player.Pos.GetViewVector();
        return (view.X * way.X + view.Y * way.Y + view.Z * way.Z) / length > .5 && ResoluteGuardians.ClearLine(player, self);
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<EntityAgent, object> steered = new();

    /// <summary>
    /// Walks a creature straight at a point for one tick, at the speed an AI task would. The physics step height carries it
    /// over single blocks. Call <see cref="Rest"/> at the start of every tick, or it keeps going.
    /// </summary>
    internal static void Walk(EntityAgent self, Vec3d to, double speed)
    {
        double dx = to.X - self.Pos.X, dz = to.Z - self.Pos.Z, distance = Math.Sqrt(dx * dx + dz * dz);
        if (distance < .05) return;
        self.Pos.Yaw = (float)Math.Atan2(dx, dz);
        self.Controls.WalkVector.Set(speed * dx / distance, 0, speed * dz / distance);
        steered.AddOrUpdate(self, self);
        if (self.OnGround && self.CollidedHorizontally) self.Pos.Motion.Y = .14;
    }

    internal static void Rest(EntityAgent self)
    {
        if (steered.Remove(self)) self.Controls.WalkVector.Set(0, 0, 0);
    }

    internal static void Animate(Entity self, string code, bool on)
    {
        if (on == self.AnimManager.IsAnimationActive(code)) return;
        if (on) self.AnimManager.StartAnimation(code);
        else self.AnimManager.StopAnimation(code);
    }
}

/// <summary>A Glirt picks up sticks, stones and weapons it walks past and throws them at players.</summary>
public sealed class EntityGlirt : EntityAgent
{
    private const string AmmoKey = "retrotale-glirt-ammo";
    private const string RolledKey = "retrotale-glirt-rolled";
    private float think;
    private float cooldown = 3;
    private float windup;
    private (EntityItem Item, Entity Target, float Damage, float Left)? flight;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server) return;
        if (flight is { } thrown) Follow(thrown, dt);
        if (!Alive) return;
        cooldown -= dt;
        if (windup > 0)
        {
            windup -= dt;
            if (windup <= 0) Throw();
            return;
        }
        think -= dt;
        if (think > 0) return;
        think = .5f;
        if (!Attributes.GetBool(RolledKey))
        {
            Attributes.SetBool(RolledKey, true);
            // Some have already found something to throw.
            if (World.Rand.Next(4) == 0 && World.GetItem(new AssetLocation(World.Rand.Next(2) == 0 ? "game:stone-granite" : "game:stick")) is { } found)
                Attributes.SetItemstack(AmmoKey, new ItemStack(found));
        }
        if (!Attributes.HasAttribute(AmmoKey))
        {
            if (World.GetNearestEntity(Pos.XYZ, 2.2f, 1.5f, entity => entity is EntityItem { Alive: true } item && IsAmmo(item.Itemstack)) is not
                EntityItem loose || flight?.Item == loose) return;
            Attributes.SetItemstack(AmmoKey, Single(loose.Itemstack.Clone()));
            loose.Itemstack.StackSize--;
            if (loose.Itemstack.StackSize <= 0) loose.Die(EnumDespawnReason.PickedUp);
            else loose.WatchedAttributes.MarkPathDirty("itemstack");
            cooldown = 2;
        }
        else if (cooldown <= 0 && Senses.Player(this, 13) is { } target && target.Pos.SquareDistanceTo(Pos) > 9 && ResoluteGuardians.ClearLine(this, target))
        {
            windup = .35f;
            Pos.Yaw = (float)Math.Atan2(target.Pos.X - Pos.X, target.Pos.Z - Pos.Z);
            AnimManager.StartAnimation("attack");
        }
    }

    private static ItemStack Single(ItemStack stack)
    {
        stack.StackSize = 1;
        return stack;
    }

    private static bool IsAmmo(ItemStack? stack) => stack?.Collectible is { } thing &&
        (thing.Code.Path == "stick" || thing.Code.Path.StartsWith("stone-", StringComparison.Ordinal) || thing.Code.Path == "flint" ||
        thing.Tool is EnumTool.Sword or EnumTool.Spear or EnumTool.Knife or EnumTool.Axe or EnumTool.Club or EnumTool.Hammer);

    private void Throw()
    {
        cooldown = 6;
        var stack = Attributes.GetItemstack(AmmoKey);
        Attributes.RemoveAttribute(AmmoKey);
        if (stack == null || !stack.ResolveBlockOrItem(World) || Senses.Player(this, 16) is not { } target) return;
        var from = Pos.XYZ.AddCopy(0, 1, 0);
        var way = target.Pos.XYZ.AddCopy(0, 1.2, 0) - from;
        double distance = way.Length();
        way.Mul(.38 / Math.Max(distance, 1));
        way.Y += .012 * distance;
        if (World.SpawnItemEntity(stack, from, way) is not EntityItem item) return;
        World.PlaySoundAt(new AssetLocation("game:sounds/player/throw"), this, null, false, 16);
        flight = (item, target, Math.Clamp(stack.Collectible.GetAttackPower(stack), 1, 5), 1.4f);
    }

    private void Follow((EntityItem Item, Entity Target, float Damage, float Left) thrown, float dt)
    {
        var (item, target, damage, left) = thrown;
        flight = left - dt > 0 && item.Alive && !item.OnGround ? thrown with { Left = left - dt } : null;
        if (!item.Alive || !target.Alive || target.Pos.XYZ.AddCopy(0, 1, 0).SquareDistanceTo(item.Pos.XYZ) > 1.5) return;
        flight = null;
        item.Pos.Motion.Mul(-.2);
        EntityCrumb.Hurt(target, this, damage);
    }
}

/// <summary>A Sod runs at first. Left alone it warms up, circles the player and chirps. Sprinting or a blow scares it off again.</summary>
public sealed class EntitySod : EntityAgent
{
    private static readonly AssetLocation Chirp = new("game:sounds/creature/coqui");
    private float afraid = 9;
    private float known;
    private float chirp = 2;
    private float angle;

    public override void OnGameTick(float dt)
    {
        Senses.Rest(this);
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server || !Alive) return;
        var player = Senses.Player(this, 9, 3) ?? World.GetNearestEntity(Pos.XYZ, 9, 3,
            entity => entity is EntityPlayer { Alive: true } visitor && visitor.Player?.WorldData.CurrentGameMode == EnumGameMode.Creative) as EntityPlayer;
        if (player == null)
        {
            if (known > 0) Senses.Animate(this, "walk", false);
            known = 0;
            return;
        }
        if (known == 0) GetBehavior<EntityBehaviorTaskAI>()?.TaskManager.StopTasks();
        known += dt;
        if (player.Controls.Sprint && player.Controls.TriesToMove) afraid = Math.Max(afraid, 4);
        afraid -= dt;
        double dx = Pos.X - player.Pos.X, dz = Pos.Z - player.Pos.Z, distance = Math.Sqrt(dx * dx + dz * dz);
        Senses.Animate(this, "walk", true);
        if (afraid > 0)
        {
            if (distance < .1) dx = distance = 1;
            Senses.Walk(this, Pos.XYZ.AddCopy(dx / distance * 4, 0, dz / distance * 4), .042);
            return;
        }
        angle = (float)Math.Atan2(dz, dx) + .7f;
        Senses.Walk(this, player.Pos.XYZ.AddCopy(Math.Cos(angle) * 2.8, 0, Math.Sin(angle) * 2.8), .034);
        chirp -= dt;
        if (chirp > 0) return;
        chirp = 2.5f + World.Rand.NextSingle() * 4;
        World.PlaySoundAt(Chirp, this, null, true, 12, .5f);
        if (OnGround) Pos.Motion.Y = .09;
    }

    public override bool ReceiveDamage(DamageSource damage, float amount)
    {
        if (damage.GetCauseEntity() is EntityPlayer) afraid = 180;
        return base.ReceiveDamage(damage, amount);
    }
}

/// <summary>Fwick live like rabbits but eat only rot. A fed pair has young after two days.</summary>
public sealed class EntityFwick : EntityAgent
{
    private const string MealsKey = "retrotale-fwick-meals";
    private const string DueKey = "retrotale-fwick-due";
    private const int Crowd = 10;
    private float think;
    private EntityItem? meal;

    public override void OnGameTick(float dt)
    {
        Senses.Rest(this);
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server || !Alive) return;
        if (meal != null)
        {
            if (!meal.Alive || meal.Pos.SquareDistanceTo(Pos) > 144) meal = null;
            else if (meal.Pos.SquareDistanceTo(Pos) > .8) Senses.Walk(this, meal.Pos.XYZ, .026);
            else Eat(meal);
            Senses.Animate(this, "walk", meal != null);
            return;
        }
        think -= dt;
        if (think > 0) return;
        think = 2;
        double now = World.Calendar.TotalHours;
        double due = Attributes.GetDouble(DueKey);
        if (due > 0 && now >= due)
        {
            Attributes.RemoveAttribute(DueKey);
            if (Neighbours(16).Length < Crowd) Bear(World.Rand.Next(1, 4));
        }
        if (Senses.Player(this, 7) != null || Attributes.GetInt(MealsKey) >= 2 && !TryPair(now)) return;
        meal = World.GetNearestEntity(Pos.XYZ, 9, 3, entity =>
            entity is EntityItem { Alive: true, Itemstack.Collectible.Code: { Domain: "game", Path: "rot" } }) as EntityItem;
    }

    private Entity[] Neighbours(float range) => World.GetEntitiesAround(Pos.XYZ, range, 6, entity => entity != this && entity.Alive &&
        entity.Pos.Dimension == Pos.Dimension && entity.Code.Path.StartsWith("fwick", StringComparison.Ordinal));

    private bool TryPair(double now)
    {
        if (Code.Path != "fwick" || Attributes.HasAttribute(DueKey)) return false;
        var mate = Neighbours(10).FirstOrDefault(entity => entity.Code.Path == "fwick" && entity.Attributes.GetInt(MealsKey) >= 2 &&
            !entity.Attributes.HasAttribute(DueKey));
        if (mate == null) return false;
        Attributes.SetInt(MealsKey, 0);
        mate.Attributes.SetInt(MealsKey, 0);
        Attributes.SetDouble(DueKey, now + 48);
        return true;
    }

    private void Eat(EntityItem food)
    {
        food.Itemstack.StackSize--;
        if (food.Itemstack.StackSize <= 0) food.Die(EnumDespawnReason.PickedUp);
        else food.WatchedAttributes.MarkPathDirty("itemstack");
        Attributes.SetInt(MealsKey, Attributes.GetInt(MealsKey) + 1);
        World.PlaySoundAt(new AssetLocation("game:sounds/player/messycraft"), this, null, true, 10, .4f);
        meal = null;
        think = 6;
    }

    private void Bear(int young)
    {
        if (World.GetEntityType(new AssetLocation("retrotale:fwick-baby")) is not { } type) return;
        for (int i = 0; i < young; i++) DiscSpawns.Spawn(World, type, Pos.AsBlockPos);
    }
}

/// <summary>A walking reishi. Its bite and stomp are ordinary melee tasks; this class adds the cloud of noxious gas.</summary>
public sealed class EntityReishin : EntityAgent
{
    private float cooldown = 6;
    private float gas;
    private float pulse;
    private Vec3d cloud = new();

    private float Spread => 3 + SelectionBox.Y2 * .35f;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server || !Alive) return;
        if (gas > 0)
        {
            gas -= dt;
            pulse -= dt;
            if (pulse > 0) return;
            pulse = .5f;
            Billow();
            foreach (var victim in World.GetEntitiesAround(cloud, Spread, Spread, entity => entity is EntityAgent { Alive: true } &&
                entity != this && !EntityFungalHole.IsFungal(entity) && entity.Pos.Dimension == Pos.Dimension &&
                (entity is not EntityPlayer || Senses.IsHuntable(entity, Pos.Dimension))))
                victim.ReceiveDamage(new DamageSource { Source = EnumDamageSource.Entity, SourceEntity = this, Type = EnumDamageType.Poison }, .75f);
            return;
        }
        cooldown -= dt;
        if (cooldown > 0) return;
        cooldown = 1;
        if (Senses.Player(this, 7) is not { } target || !ResoluteGuardians.ClearLine(this, target)) return;
        cooldown = 14;
        gas = 5;
        pulse = .6f;
        double yaw = Pos.Yaw;
        cloud = Pos.XYZ.AddCopy(Math.Sin(yaw) * 2, 1.2, Math.Cos(yaw) * 2);
        AnimManager.StartAnimation("gas");
        World.PlaySoundAt(new AssetLocation("game:sounds/effect/extinguish"), this, null, false, 24, 1);
    }

    private void Billow()
    {
        var spread = (double)Spread;
        World.SpawnParticles(new SimpleParticleProperties(26, 38, ColorUtil.ToRgba(105, 132, 122, 66),
            cloud.AddCopy(-spread * .7, -1, -spread * .7), cloud.AddCopy(spread * .7, 1.4, spread * .7),
            new Vec3f(-.2f, .02f, -.2f), new Vec3f(.2f, .22f, .2f), 1.8f, 0, .6f, 1.5f, EnumParticleModel.Quad)
        {
            OpacityEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, -55),
            SizeEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, .8f)
        });
    }
}

/// <summary>
/// Hairy and twice as tall. It creeps only while nobody looks. Once it is within 8 blocks and the player looks away,
/// it screams, charges and starts to eat them.
/// </summary>
public sealed class EntitySpinyTiollic : EntityAgent
{
    private enum Mood { Waiting, Sneaking, Screaming, Charging, Eating }
    private static readonly AssetLocation Scream = new("game:sounds/creature/shiver/shock");
    private Mood mood;
    private float time;
    private float bite;
    private float look;
    private bool watched;

    public override void OnGameTick(float dt)
    {
        Senses.Rest(this);
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server || !Alive) return;
        time += dt;
        var prey = Senses.Player(this, mood >= Mood.Charging ? 34 : 26, 10);
        if (prey == null)
        {
            Change(Mood.Waiting);
            return;
        }
        look -= dt;
        if (look <= 0)
        {
            look = .15f;
            watched = World.GetEntitiesAround(Pos.XYZ, 40, 16, entity => entity is EntityPlayer { Alive: true })
                .Any(entity => Senses.Watches((EntityPlayer)entity, this));
        }
        double distance = Math.Sqrt(prey.Pos.SquareDistanceTo(Pos));
        switch (mood)
        {
            case Mood.Waiting:
            case Mood.Sneaking:
                if (watched)
                {
                    Change(Mood.Waiting);
                    Pos.Motion.X = Pos.Motion.Z = 0;
                }
                else if (distance < 8)
                {
                    Change(Mood.Screaming);
                    World.PlaySoundAt(Scream, this, null, false, 40, 1.2f);
                    AnimManager.StartAnimation("scream");
                }
                else
                {
                    Change(Mood.Sneaking);
                    Senses.Walk(this, prey.Pos.XYZ, .013);
                }
                break;
            case Mood.Screaming:
                Pos.Yaw = (float)Math.Atan2(prey.Pos.X - Pos.X, prey.Pos.Z - Pos.Z);
                if (time > .9f) Change(Mood.Charging);
                break;
            case Mood.Charging:
                Senses.Walk(this, prey.Pos.XYZ, .068);
                if (distance < 1.7) Change(Mood.Eating);
                else if (time > 14) Change(Mood.Waiting);
                break;
            case Mood.Eating:
                if (distance > 2.6)
                {
                    Change(Mood.Charging);
                    break;
                }
                if (distance > 1) Senses.Walk(this, prey.Pos.XYZ, .03);
                bite -= dt;
                if (bite > 0) break;
                bite = .8f;
                AnimManager.StartAnimation("attack");
                EntityCrumb.Hurt(prey, this, 3);
                World.PlaySoundAt(new AssetLocation("game:sounds/player/messycraft"), this, null, true, 16, .9f);
                if (GetBehavior<EntityBehaviorHealth>() is { } health) health.Health = Math.Min(health.MaxHealth, health.Health + 1);
                break;
        }
    }

    private void Change(Mood next)
    {
        if (mood == next) return;
        mood = next;
        time = 0;
        Senses.Animate(this, "walk", next is Mood.Sneaking or Mood.Charging);
    }

    public override bool ReceiveDamage(DamageSource damage, float amount)
    {
        // Hurting it from a distance also ends the act.
        if (World.Side == EnumAppSide.Server && Alive && mood < Mood.Screaming && damage.GetCauseEntity() is EntityPlayer) Change(Mood.Charging);
        return base.ReceiveDamage(damage, amount);
    }
}
