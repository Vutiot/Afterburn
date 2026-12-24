using System;
using System.Numerics;

namespace Afterburn.Rules
{
    /// <summary>
    /// Experimental, to compare with HoverFlight. Flies like a car in the air in Rocket League: thrust only
    /// along the nose, constant gravity, no drag, and free rotation with no limit. It leaves the hover rule
    /// FR-1 on purpose: without thrust the Ship falls.
    /// </summary>
    public sealed class RocketFlight : IFlightModel
    {
        public FlightModelTuning Tuning(GameTuningData tuning) => tuning.Rocket;

        /// <summary>Only the player's own thrust stops a fall, so there is nothing to remember.</summary>
        public FlightMemory Start(Vector3 velocity, GameTuningData tuning) => default;

        /// <summary>
        /// Like a dodge: where the left stick or its keys point, as seen from the Ship. The triggers only
        /// push along the nose, so they give no direction.
        /// </summary>
        public ShipInput DashSteering(in ShipInput input) => input.StickSteering();

        /// <summary>
        /// Where damping holds a full turn of the mouse. Damping never waits for the mouse, so the same movement
        /// of it turns the Ship as far, fast or slow. Only a flick that asks for more than MouseCarrySeconds can
        /// keep loses the rest, as in every flight model. A held stick turns a little faster than this.
        /// </summary>
        public Vector2 TurnSpeed(float speed, GameTuningData tuning) => new Vector2(
            tuning.Rocket.YawAcceleration / tuning.Rocket.YawDamping,
            tuning.Rocket.PitchAcceleration / tuning.Rocket.PitchDamping) / FlightMath.DegreesToRadians;

        public Vector3 LinearAcceleration(
            in ShipInput input, in ShipMotion ship, ref FlightMemory memory, GameTuningData gameTuning, float tickSeconds)
        {
            var tuning = gameTuning.Rocket;
            var forward = MathF.Max(input.RightTrigger, MathF.Max(input.Keys.Z, input.Keys.Y));
            var reverse = MathF.Max(input.LeftTrigger, MathF.Max(-input.Keys.Z, -input.Keys.Y));
            memory.Thrust = forward;

            var nose = Vector3.Transform(Vector3.UnitZ, ship.Rotation);
            var thrust = nose * (forward * tuning.ForwardThrust - reverse * tuning.ReverseThrust);
            var next = FlightMath.Push(ship.Velocity, thrust * tickSeconds, tuning.MaxSpeed)
                - Vector3.UnitY * (tuning.GravityWithEngines * tickSeconds);
            // No drag: only what a Dash or a fall adds beyond the maximum speed fades.
            next = FlightMath.SlowTo(next, tuning.MaxSpeed, tuning.OverspeedFade * tickSeconds);
            // Pushing forward keeps it, as far as the nose points along the movement.
            next += KeptSpeed.Correction(
                ship.Velocity, next, FlightMath.Along(nose * (forward - reverse), ship.Velocity),
                tuning.DashKept, ship.DashSpeedLeft, tuning.MaxSpeed, gameTuning.KeptSpeed, tickSeconds);
            return (next - ship.Velocity) / tickSeconds;
        }

        /// <summary>
        /// Everything is measured on the Ship itself and never against the horizon, so nothing changes
        /// when the nose passes straight up or down.
        /// </summary>
        public Vector3 AngularAcceleration(
            in ShipInput input, in ShipMotion ship, GameTuningData gameTuning, float tickSeconds)
        {
            var tuning = gameTuning.Rocket;
            var roll = MathF.Abs(input.Stick.X) > MathF.Abs(input.Keys.X) ? input.Stick.X : input.Keys.X;
            // X is the Ship's right, Y its own up and Z its nose. Nose up and roll to the right are negative.
            var turning = Vector3.Transform(ship.AngularVelocity, Quaternion.Conjugate(ship.Rotation));
            var acceleration = new Vector3(
                -input.Pitch * tuning.PitchAcceleration
                    - turning.X * tuning.PitchDamping * (1f - MathF.Abs(input.HeldTurn.Y)),
                input.Yaw * tuning.YawAcceleration
                    - turning.Y * tuning.YawDamping * (1f - MathF.Abs(input.HeldTurn.X)),
                -roll * tuning.RollAcceleration - turning.Z * tuning.RollDamping);

            // A Ship that turns faster, for instance after a crash, is brought back by the strongest axis.
            var most = MathF.Max(tuning.MaxTurnSpeed, turning.Length() - tuning.RollAcceleration * tickSeconds);
            var next = FlightMath.LimitLength(turning + acceleration * tickSeconds, most);
            return Vector3.Transform((next - turning) / tickSeconds, ship.Rotation);
        }
    }

    /// <summary>
    /// Turning is in radians here, and not in degrees, so that it can be compared with the published values
    /// of Rocket League.
    /// </summary>
    [Serializable]
    public sealed class RocketTuning : FlightModelTuning
    {
        public float ForwardThrust;
        public float ReverseThrust;

        /// <summary>What still pulls the Ship down with its Engines on, per second squared.</summary>
        public float GravityWithEngines;

        /// <summary>How fast speed above MaxSpeed fades when none is kept, per second squared.</summary>
        public float OverspeedFade;

        /// <summary>
        /// How much of the speed of a Dash the player keeps by pushing forward. At 1 it stays, at 0 it fades by
        /// itself, and at 0.5 it fades half as fast.
        /// </summary>
        public float DashKept;

        public float PitchAcceleration;
        public float YawAcceleration;
        public float RollAcceleration;

        /// <summary>
        /// How eagerly turning stops, per second. A fully pushed stick suspends it, except for roll. The mouse
        /// does not.
        /// </summary>
        public float PitchDamping;
        public float YawDamping;
        public float RollDamping;

        /// <summary>For all axes together, in radians per second.</summary>
        public float MaxTurnSpeed;

        public override string FindProblem(float ticksPerSecond = float.PositiveInfinity)
        {
            if (!AllAboveZero(MaxSpeed, ForwardThrust, ReverseThrust, GravityWithEngines))
                return "MaxSpeed, ForwardThrust, ReverseThrust and GravityWithEngines must be above 0.";
            if (!(AllAboveZero(OverspeedFade) && OverspeedFade > GravityWithEngines))
                return "OverspeedFade must be above GravityWithEngines, or a dive would never stop getting faster.";
            if (!AllAboveZero(PitchAcceleration, YawAcceleration, RollAcceleration, MaxTurnSpeed))
                return "PitchAcceleration, YawAcceleration, RollAcceleration and MaxTurnSpeed must be above 0.";
            if (!AllAboveZero(PitchDamping, YawDamping, RollDamping))
                return "PitchDamping, YawDamping and RollDamping must be above 0, or the Ship would spin for ever.";
            if (!(MathF.Max(PitchDamping, MathF.Max(YawDamping, RollDamping)) <= ticksPerSecond))
                return "PitchDamping, YawDamping and RollDamping must be at most TicksPerSecond.";
            return FindDashKeptProblem(DashKept);
        }
    }
}
