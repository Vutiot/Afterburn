using System;
using System.Numerics;

namespace Afterburn.Rules
{
    /// <summary>
    /// Experimental, to compare with HoverFlight. Inspired by a car in the air in Rocket League, made easy to
    /// steer: only the nose pushes, the Ship loops and rolls without any limit, and it can flip. The Engines carry
    /// its whole weight, so it holds its height, but there is no thrust sideways or up. Its grip is far looser
    /// than in GripDrift: the nose turns at once and the movement follows later, unless thrust helps.
    /// </summary>
    public sealed class RocketFlight : IFlightModel
    {
        /// <summary>
        /// How much faster than its mean speed a flip may turn to catch up with its plan, for instance after
        /// touching a wall. The plan itself reaches 1.5.
        /// </summary>
        private const float FlipCatchUp = 2f;

        /// <summary>
        /// A slower Ship stands still. Rounding hides where it goes, and it can get this slow by coasting for a minute.
        /// </summary>
        private const float LeastSpeed = 1e-6f;

        public FlightModelTuning Tuning(GameTuningData tuning) => tuning.Rocket;

        public FlightMemory Start(Vector3 velocity, GameTuningData tuning) =>
            new FlightMemory { FallSpeed = MathF.Max(0f, -velocity.Y) };

        /// <summary>
        /// Like a dodge: where the left stick or its keys point, as seen from the Ship. The triggers only
        /// push and brake, so they give no direction.
        /// </summary>
        public ShipInput DashSteering(in ShipInput input) => input.StickSteering();

        public Vector2 TurnSpeed(float speed, GameTuningData tuning) =>
            new Vector2(tuning.Rocket.YawSpeed, tuning.Rocket.PitchSpeed);

        public Vector3 LinearAcceleration(
            in ShipInput input, in ShipMotion ship, ref FlightMemory memory, GameTuningData gameTuning, float tickSeconds)
        {
            // As in HoverFlight, relit Engines stop a fall at their own pace, and the Ship flies as if it was not
            // falling. The floor, for instance, may have stopped the fall already.
            var fall = Math.Clamp(-ship.Velocity.Y, 0f, memory.FallSpeed);
            memory.FallSpeed = MathF.Max(0f, fall - gameTuning.Flight.FallRecovery * tickSeconds);
            var velocity = ship.Velocity + Vector3.UnitY * fall;

            // In a flip the nose points everywhere, so the Ship just goes on the way it went.
            var flips = ship.FlipRotation != null;
            memory.Thrust = flips ? 0f : MathF.Max(input.RightTrigger, MathF.Max(input.Keys.Z, input.Keys.Y));
            var next = flips ? velocity : Fly(input, ship, velocity, memory.Thrust, gameTuning, tickSeconds);

            var falling = -Vector3.UnitY * memory.FallSpeed;
            if (fall > 0f)
            {
                // Thrust may add to the fall, but not beyond MaxSpeed, or cutting the Engines in a dive would pay
                // off. A Ship that a Dash made faster gets no thrust anyway. It never helps to stop the fall.
                if (next.Y < 0f && velocity.Length() <= gameTuning.Rocket.MaxSpeed + KeptSpeed.Rounding)
                    next = FlightMath.LimitLength(
                        next + falling, MathF.Max(gameTuning.Rocket.MaxSpeed, (velocity + falling).Length())) - falling;
                next.Y = MathF.Min(0f, next.Y);
            }
            return (next + falling - ship.Velocity) / tickSeconds;
        }

        /// <summary>The velocity after a tick of thrust, brake and grip.</summary>
        /// <param name="velocity">Without a fall that relit Engines still have to stop.</param>
        private static Vector3 Fly(
            in ShipInput input, in ShipMotion ship, Vector3 velocity, float thrust, GameTuningData gameTuning,
            float tickSeconds)
        {
            var tuning = gameTuning.Rocket;
            var brake = MathF.Max(input.LeftTrigger, MathF.Max(-input.Keys.Z, -input.Keys.Y));
            var nose = Vector3.Transform(Vector3.UnitZ, ship.Rotation);
            // A roll does not move the nose.
            var turning = Vector3.Cross(ship.AngularVelocity, nose).Length();
            var turnGrip = FlightMath.TurnGrip(tuning.TurnGrip, turning, tuning.YawSpeed);
            var next = Follow(velocity, nose, thrust, turnGrip, tuning, tickSeconds);
            next = FlightMath.Push(next, nose * (thrust * tuning.ForwardThrust * tickSeconds), tuning.MaxSpeed);
            // Against the movement and not against the nose, so it only stops the Ship and never sends it back.
            next = FlightMath.SlowTo(next, 0f, brake * tuning.Braking * tickSeconds);
            // Pushing forward keeps the speed of a Dash, as far as the nose points along the movement.
            var push = MathF.Max(-1f, FlightMath.Along(nose * thrust, velocity) - brake);
            return next + KeptSpeed.Correction(
                velocity, next, push,
                tuning.DashKept, ship.DashSpeedLeft, tuning.MaxSpeed, gameTuning.KeptSpeed, tickSeconds, turnGrip);
        }

        /// <summary>The movement turns to the nose, and slows down without thrust.</summary>
        private static Vector3 Follow(
            Vector3 velocity, Vector3 nose, float thrust, float turnGrip, RocketTuning tuning, float tickSeconds)
        {
            var speed = velocity.Length();
            if (speed < LeastSpeed)
                return Vector3.Zero;
            var along = FlightMath.Along(nose, velocity);
            var share = FlightMath.ShareClosed(tickSeconds, tuning.GripSeconds / turnGrip);
            // The further the Ship slides the stronger, or in a long turn the nose would overtake the movement and
            // thrust would brake: 1 without a slide and 2 when the nose points aside. Further back it fades, so a
            // Ship can also fly backwards, for instance after a Dash to the back.
            var strength = 2f / MathF.Max(0.5f, 1f + along) * Math.Clamp(1f + 2f * along, 0f, 1f);
            var turned = velocity + (nose * speed - velocity * along) * (strength * share);

            // Thrust carries the Ship through a slide without a loss, but it does not go beyond MaxSpeed.
            var coasting = MathF.Exp(-tickSeconds / tuning.CoastSeconds);
            var sliding = speed * coasting * (1f - share * (1f - MathF.Abs(along)));
            var carried = MathF.Min(speed, tuning.MaxSpeed);
            carried = MathF.Max(sliding, MathF.Max(carried * coasting, carried - tuning.MostCoasting * tickSeconds));
            return turned * ((sliding + (carried - sliding) * thrust) / turned.Length());
        }

        /// <summary>
        /// The stick asks for a speed of turning, around the axes of the Ship itself and never against the
        /// horizon, so nothing changes when the nose passes straight up or down.
        /// </summary>
        public Vector3 AngularAcceleration(
            in ShipInput input, in ShipMotion ship, GameTuningData gameTuning, float tickSeconds)
        {
            var tuning = gameTuning.Rocket;
            if (ship.FlipRotation is Quaternion planned)
                return (TurnTo(planned, ship, tickSeconds) - ship.AngularVelocity) / tickSeconds;

            // The mouse is fine enough already, so the part that no stick holds stays as it is.
            var held = input.HeldTurn;
            var turn = new Vector2(input.Yaw, input.Pitch) - held + held * Softening(held.Length(), tuning);
            var roll = input.Roll * Softening(input.Roll, tuning);
            // X is the Ship's right, Y its own up and Z its nose. Nose up and roll to the right are negative.
            var wanted = new Vector3(
                -Math.Clamp(turn.Y, -1f, 1f) * tuning.PitchSpeed,
                Math.Clamp(turn.X, -1f, 1f) * tuning.YawSpeed,
                -roll * tuning.RollSpeed - Leveling(ship, tuning)) * FlightMath.DegreesToRadians;
            return (Vector3.Transform(wanted, ship.Rotation) - ship.AngularVelocity)
                * (FlightMath.ShareClosed(tickSeconds, tuning.TurnSeconds) / tickSeconds);
        }

        /// <summary>
        /// The share of what a stick asks: less around its middle, to aim finely, and everything at its edge.
        /// </summary>
        /// <param name="pushed">How far, in any direction.</param>
        private static float Softening(float pushed, RocketTuning tuning) =>
            1f - tuning.StickSoftness * MathF.Max(0f, 1f - pushed * pushed);

        /// <summary>
        /// How fast to roll back to level wings, in degrees per second. It follows the height of the right wing,
        /// so it gets softer near the end, and with the nose straight up or down there is nothing to level.
        /// </summary>
        private static float Leveling(in ShipMotion ship, RocketTuning tuning)
        {
            if (ship.SteadySeconds < tuning.LevelingAfter)
                return 0f;
            var right = Vector3.Transform(Vector3.UnitX, ship.Rotation).Y;
            var up = Vector3.Transform(Vector3.UnitY, ship.Rotation).Y;
            var rolled = MathF.Atan2(MathF.Abs(right), up) / FlightMath.DegreesToRadians;
            return rolled <= tuning.LevelingUpTo ? right * tuning.LevelingSpeed : 0f;
        }

        /// <summary>The turning that leads to a rotation within this tick, or as far as a flip may turn.</summary>
        private static Vector3 TurnTo(Quaternion planned, in ShipMotion ship, float tickSeconds)
        {
            var turn = planned * Quaternion.Conjugate(ship.Rotation);
            // The same rotation, the short way round.
            if (turn.W < 0f)
                turn = Quaternion.Negate(turn);
            var axis = new Vector3(turn.X, turn.Y, turn.Z);
            var length = axis.Length();
            if (length == 0f)
                return Vector3.Zero;
            var turning = axis * (2f * MathF.Atan2(length, turn.W) / (length * tickSeconds));
            return FlightMath.LimitLength(turning, FlipCatchUp * 2f * MathF.PI / ship.FlipSeconds);
        }
    }

    [Serializable]
    public sealed class RocketTuning : FlightModelTuning
    {
        public float ForwardThrust;

        /// <summary>With the trigger fully pulled, on top of coasting, per second squared.</summary>
        public float Braking;

        /// <summary>About two thirds of the speed are gone after this time without thrust.</summary>
        public float CoastSeconds;

        /// <summary>
        /// With full thrust coasting takes no more than this, per second squared. Or it would take so much from a
        /// high MaxSpeed that no turn could keep it.
        /// </summary>
        public float MostCoasting;

        /// <summary>
        /// About two thirds of a small slide are gone after this time without thrust. The grip is stronger in a
        /// larger one.
        /// </summary>
        public float GripSeconds;

        /// <summary>
        /// How many times stronger the grip is in a full turn, which then costs as many times less of a Dash.
        /// With 4 times as much, a Ship can turn twice as fast and loses no more speed.
        /// </summary>
        public float TurnGrip;

        /// <summary>
        /// How much of the speed of a Dash the player keeps by pushing forward. At 1 it stays, at 0 it fades by
        /// itself, and at 0.5 it fades half as fast.
        /// </summary>
        public float DashKept;

        /// <summary>With the stick fully pushed, in degrees per second. They are the same at any speed.</summary>
        public float PitchSpeed;
        public float YawSpeed;
        public float RollSpeed;

        /// <summary>About two thirds of a change of turning are done after this time.</summary>
        public float TurnSeconds;

        /// <summary>
        /// How little a stick does around its middle, from 0 to 1. At 0 turning follows the stick, and at 0.4 it
        /// starts with 0.4 less. The full speed is always at the edge of the stick.
        /// </summary>
        public float StickSoftness;

        /// <summary>
        /// How fast the wings become level by themselves, in degrees per second, for a Ship on its side. 0 means
        /// never. It never turns the nose.
        /// </summary>
        public float LevelingSpeed;

        /// <summary>In seconds without any turning asked for by the player.</summary>
        public float LevelingAfter;

        /// <summary>
        /// In degrees. A Ship that is rolled further stays as it is, because it flies upside down on purpose. At
        /// 180 it always becomes level.
        /// </summary>
        public float LevelingUpTo;

        /// <summary>For a full turn. A flip that has begun keeps its time.</summary>
        public float FlipSeconds;

        /// <summary>In seconds, from one flip to the next.</summary>
        public float FlipCooldown;

        /// <summary>
        /// The left stick also rolls the Ship while it goes to the side of a flip. If that began less than this before
        /// the press, in seconds, the flip takes the roll back.
        /// </summary>
        public float FlipChoiceSeconds;

        /// <summary>
        /// The flip takes back less and less of a longer roll, and nothing after this many seconds more, because
        /// that one was made on purpose.
        /// </summary>
        public float FlipChoiceFade;

        public override string FindProblem(float ticksPerSecond = float.PositiveInfinity)
        {
            // Shorter, and it is a jump that no body can follow.
            const float leastFlipSeconds = 0.25f;
            // Fewer, and a flip could turn halfway round in one tick, where no way back is the short one.
            const float leastFlipTicks = 8f;
            if (!AllAboveZero(MaxSpeed, ForwardThrust, Braking, CoastSeconds, MostCoasting, GripSeconds))
                return "MaxSpeed, ForwardThrust, Braking, CoastSeconds, MostCoasting and GripSeconds must be above 0.";
            if (!(TurnGrip >= 1f && float.IsFinite(TurnGrip)))
                return "TurnGrip must be at least 1.";
            if (!AllAboveZero(PitchSpeed, YawSpeed, RollSpeed, TurnSeconds))
                return "PitchSpeed, YawSpeed, RollSpeed and TurnSeconds must be above 0.";
            if (!(StickSoftness >= 0f && StickSoftness <= 1f))
                return "StickSoftness must be from 0 to 1.";
            if (!(LevelingSpeed >= 0f && LevelingAfter >= 0f && LevelingUpTo >= 0f && LevelingUpTo <= 180f))
                return "LevelingSpeed and LevelingAfter must be at least 0, and LevelingUpTo from 0 to 180.";
            if (!(MathF.Min(1f / TurnSeconds, ticksPerSecond)
                >= LowestSafeResponseRatio * LevelingSpeed * FlightMath.DegreesToRadians))
                return "LevelingSpeed is too high for this TurnSeconds, so the wings would swing.";
            if (!(FlipSeconds >= leastFlipSeconds && float.IsFinite(FlipSeconds)
                && FlipSeconds * ticksPerSecond >= leastFlipTicks))
                return $"FlipSeconds must be at least {leastFlipSeconds}, and last at least {leastFlipTicks} ticks.";
            if (!(FlipCooldown >= FlipSeconds && float.IsFinite(FlipCooldown)))
                return "FlipCooldown must be at least FlipSeconds.";
            if (!(FlipChoiceSeconds >= 0f && float.IsFinite(FlipChoiceSeconds)))
                return "FlipChoiceSeconds must be at least 0.";
            if (!AllAboveZero(FlipChoiceFade))
                return "FlipChoiceFade must be above 0.";
            return FindDashKeptProblem(DashKept);
        }
    }
}
