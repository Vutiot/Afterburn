using System;
using System.Numerics;

namespace Afterburn.Rules
{
    /// <summary>
    /// The game's own flight. Thrust goes any way at once, and the Ship stops and hovers without it.
    /// Directions follow Unity: X right, Y up, Z forward, and positive angles turn clockwise
    /// when looking along the axis.
    /// </summary>
    public sealed class HoverFlight : IFlightModel
    {
        public FlightModelTuning Tuning(GameTuningData tuning) => tuning.Flight;

        public FlightMemory Start(Vector3 velocity, GameTuningData tuning) =>
            new FlightMemory { FallSpeed = MathF.Max(0f, -velocity.Y) };

        public ShipInput DashSteering(in ShipInput input) => input;

        public Vector2 TurnSpeed(float speed, GameTuningData tuning) =>
            new Vector2(tuning.Flight.YawSpeed, tuning.Flight.PitchSpeed);

        /// <summary>
        /// Moves the velocity towards the one asked for. Both lie within the maximum speed and each
        /// tick goes at most all the way, so thrust alone can never exceed that speed. Only a Dash can, and
        /// steering along the movement keeps its speed.
        /// </summary>
        public Vector3 LinearAcceleration(
            in ShipInput input, in ShipMotion ship, ref FlightMemory memory, GameTuningData gameTuning, float tickSeconds)
        {
            var tuning = gameTuning.Flight;
            var velocity = ship.Velocity;
            memory.Thrust = input.Move.Length();

            var steered = SteeredDirection(input, ship.Rotation);
            var wanted = steered * tuning.MaxSpeed;
            // Between the two for a partly pushed stick, so there is no jump when it is released.
            var limit = tuning.Braking + (tuning.Acceleration - tuning.Braking) * input.Move.Length();

            // The floor, for instance, may have stopped the fall already.
            var fall = Math.Clamp(-velocity.Y, 0f, memory.FallSpeed);
            var fallSpeed = memory.FallSpeed = MathF.Max(0f, fall - tuning.FallRecovery * tickSeconds);
            if (fall > 0f)
            {
                // Thrust works as if the Ship was not falling, so it stays just as sharp. It may add
                // to the fall, but never helps to stop it.
                velocity.Y += fall;
                wanted.Y = MathF.Min(0f, wanted.Y + fallSpeed);
            }
            var acceleration = FadeDash(
                velocity, Approach(velocity, wanted, tuning.MoveResponse, limit, tickSeconds), tuning, tickSeconds);
            // Steering along the movement keeps the speed whatever its direction, so a Dash to the side or up too.
            var kept = KeptSpeed.Correction(
                velocity, velocity + acceleration * tickSeconds, FlightMath.Along(steered, velocity),
                tuning.DashKept, ship.DashSpeedLeft, tuning.MaxSpeed, gameTuning.KeptSpeed, tickSeconds);
            return acceleration + kept / tickSeconds + Vector3.UnitY * ((fall - fallSpeed) / tickSeconds);
        }

        /// <summary>
        /// Normal thrust would erase a Dash almost at once. So above the maximum speed it may turn the
        /// Ship as usual, but the speed itself only fades at its own pace.
        /// </summary>
        private static Vector3 FadeDash(Vector3 velocity, Vector3 acceleration, FlightTuning tuning, float tickSeconds)
        {
            var leastSpeed = velocity.Length() - tuning.DashFade * tickSeconds;
            var next = velocity + acceleration * tickSeconds;
            var nextSpeed = next.Length();
            if (leastSpeed <= tuning.MaxSpeed || nextSpeed >= leastSpeed)
                return acceleration;
            // Thrust strong enough to stop the Ship within a tick leaves no direction, so it keeps its own.
            var kept = nextSpeed > 0f ? next * (leastSpeed / nextSpeed) : velocity * (leastSpeed / velocity.Length());
            return (kept - velocity) / tickSeconds;
        }

        /// <summary>The way the player steers, in world space, with a length of at most 1.</summary>
        public static Vector3 SteeredDirection(in ShipInput input, Quaternion rotation)
        {
            var horizontalInput = new Vector3(input.Move.X, 0f, input.Move.Z);
            // Sideways and forward follow the Ship; vertical follows the world, like the camera.
            return FlightMath.LimitLength(Vector3.Transform(horizontalInput, rotation) + Vector3.UnitY * input.Move.Y, 1f);
        }

        public Vector3 AngularAcceleration(
            in ShipInput input, in ShipMotion ship, GameTuningData gameTuning, float tickSeconds)
        {
            var tuning = gameTuning.Flight;
            var wanted = FlightMath.LevelTurn(
                input.Yaw, input.Pitch, ship.Rotation,
                tuning.YawSpeed, tuning.PitchSpeed, tuning.MaxPitch, tuning.LevelingResponse);
            return Approach(
                ship.AngularVelocity, wanted, tuning.TurnResponse,
                tuning.TurnAcceleration * FlightMath.DegreesToRadians, tickSeconds);
        }

        private static Vector3 Approach(
            Vector3 current, Vector3 wanted, float response, float maxAcceleration, float tickSeconds)
        {
            var responsePerTick = MathF.Min(response, 1f / tickSeconds);
            return FlightMath.LimitLength((wanted - current) * responsePerTick, maxAcceleration);
        }
    }
}
