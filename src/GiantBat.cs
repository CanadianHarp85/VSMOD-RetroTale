using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace RetroTale;

/// <summary>A player-sized bat. It circles its roost, swoops at survival players, bites once and climbs away again.</summary>
public sealed class EntityGiantBat : EntityAgent
{
    private static readonly AssetLocation Swoop = new("game:sounds/effect/swoosh");
    private Vec3d? roost;
    private Entity? prey;
    private float think;
    private float retreat;
    private float detour;
    private float phase;
    private Vec3d aim = new();

    public override bool ApplyGravity => !Alive;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server || !Alive) return;
        dt = Math.Min(dt, .2f);
        roost ??= Pos.XYZ.Clone();
        phase += dt * .55f;
        think -= dt;
        retreat -= dt;
        detour -= dt;
        if (think <= 0)
        {
            think = .5f;
            prey = World.GetNearestEntity(Pos.XYZ, prey == null ? 18 : 28, 16, entity =>
                entity is EntityPlayer { Alive: true, Teleporting: false } player && player.Pos.Dimension == Pos.Dimension &&
                player.Player?.WorldData.CurrentGameMode is EnumGameMode.Survival or EnumGameMode.Guest);
            if (prey != null && !ResoluteGuardians.ClearLine(this, prey)) prey = null;
        }

        double speed = .055;
        double turn = phase + EntityId % 17;
        if (detour <= 0)
        {
            if (prey == null || retreat > 0)
            {
                var centre = prey?.Pos.XYZ ?? roost;
                aim = centre.AddCopy(Math.Cos(turn) * 7, (prey == null ? 1.5 : 5) + Math.Sin(turn * 1.7) * 1.4, Math.Sin(turn) * 7);
            }
            else
            {
                aim = prey.Pos.XYZ.AddCopy(0, prey.SelectionBox.Y2 * .6 - .4, 0);
                speed = .095;
                if (Pos.XYZ.SquareDistanceTo(aim) < 2.1)
                {
                    AnimManager.StartAnimation("attack");
                    EntityCrumb.Hurt(prey, this, 4);
                    World.PlaySoundAt(Swoop, this, null, false, 20, .7f);
                    retreat = 3 + World.Rand.NextSingle() * 2.5f;
                }
            }
            if (CollidedHorizontally)
            {
                detour = .7f;
                double angle = World.Rand.NextDouble() * Math.Tau;
                aim = Pos.XYZ.AddCopy(Math.Cos(angle) * 5, 2.5, Math.Sin(angle) * 5);
            }
        }

        var way = aim - Pos.XYZ;
        double distance = way.Length();
        if (distance < .05) return;
        way.Mul(speed / distance);
        double blend = Math.Min(1, dt * 4);
        var motion = Pos.Motion;
        motion.Set(motion.X + (way.X - motion.X) * blend, motion.Y + (way.Y - motion.Y) * blend, motion.Z + (way.Z - motion.Z) * blend);
        // Leaves the ground at once if it was knocked down.
        if (OnGround) motion.Y = Math.Max(motion.Y, .06);
        if (motion.X * motion.X + motion.Z * motion.Z > .0001) Pos.Yaw = (float)Math.Atan2(motion.X, motion.Z);
        if (speed > .06 && !AnimManager.IsAnimationActive("walk")) AnimManager.StartAnimation("walk");
        else if (speed <= .06) AnimManager.StopAnimation("walk");
    }
}
