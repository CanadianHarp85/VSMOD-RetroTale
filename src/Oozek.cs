using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace RetroTale;

public sealed class EntityOozek : EntityAgent
{
    private const string Host = "retrotale-oozek-host";
    private const string Time = "retrotale-oozek-time";
    private const string Damage = "retrotale-oozek-damage";
    private const string Sat = "retrotale-oozek-sat";
    private float cooldown;
    private float retreat;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server || !Alive) return;
        cooldown -= dt;
        retreat -= dt;
        long id = Attributes.GetLong(Host);
        if (id != 0)
        {
            if (World.GetEntityById(id) is not EntityPlayer { Alive: true, Teleporting: false } host ||
                host.Pos.Dimension != Pos.Dimension || host.Pos.SquareDistanceTo(Pos) > 36)
            {
                Detach();
                return;
            }
            Pos.SetPos(host.Pos.X, host.Pos.Y + .15, host.Pos.Z);
            Pos.Motion.Set(0, 0, 0);
            if (host.Controls.FloorSitting) Attributes.SetBool(Sat, true);
            if (Attributes.GetBool(Sat) && host.Controls.Jump)
            {
                Detach();
                return;
            }
            float time = Attributes.GetFloat(Time) + dt;
            Attributes.SetFloat(Time, time);
            if (time < 20 || cooldown > 0 || host.GetBehavior<EntityBehaviorHealth>() is not { } health) return;
            cooldown = 1;
            float before = health.Health;
            EntityCrumb.Hurt(host, this, 1);
            float damage = Attributes.GetFloat(Damage) + Math.Max(0, before - health.Health);
            Attributes.SetFloat(Damage, damage);
            if (damage >= 10) Grow();
            return;
        }

        var target = World.GetNearestEntity(Pos.XYZ, 10, 3, e => e is EntityPlayer { Alive: true, Teleporting: false } player &&
            player.Pos.Dimension == Pos.Dimension && player.Player?.WorldData.CurrentGameMode == EnumGameMode.Survival);
        if (target == null) return;
        double dx = target.Pos.X - Pos.X, dz = target.Pos.Z - Pos.Z;
        double distance = Math.Sqrt(dx * dx + dz * dz);
        if (retreat <= 0 && distance < 1 && Math.Abs(target.Pos.Y - Pos.Y) < 1)
        {
            if (Code.Path == "oozek") Attributes.SetLong(Host, target.EntityId);
            else if (cooldown <= 0)
            {
                EntityCrumb.Hurt(target, this, 2);
                cooldown = 1.5f;
            }
            return;
        }
        if (distance < .01) dx = distance = 1;
        double speed = retreat > 0 ? -.035 : .018;
        Pos.Motion.X = speed * dx / distance;
        Pos.Motion.Z = speed * dz / distance;
        if (OnGround && CollidedHorizontally) Pos.Motion.Y = .15;
    }

    private void Detach()
    {
        Attributes.RemoveAttribute(Host);
        Attributes.RemoveAttribute(Sat);
        Attributes.RemoveAttribute(Time);
        Attributes.RemoveAttribute(Damage);
        retreat = 10;
    }

    private void Grow()
    {
        var type = World.GetEntityType(new AssetLocation("retrotale:oozek-grown"));
        if (type == null) return;
        var grown = World.ClassRegistry.CreateEntity(type);
        grown.Pos.SetPos(Pos.X + .75, Pos.Y, Pos.Z);
        grown.Pos.Dimension = Pos.Dimension;
        World.SpawnEntity(grown);
        ((IServerWorldAccessor)World).DespawnEntity(this, new EntityDespawnData { Reason = EnumDespawnReason.Removed });
    }
}
