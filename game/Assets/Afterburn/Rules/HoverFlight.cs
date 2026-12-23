using System;
using System.Numerics;

namespace Afterburn.Rules
{
    /// <summary>
    /// Turns a ShipInput into accelerations; the simulation applies them. Thrust needs the Engines,
    /// turning does not.
    /// Directions follow Unity: X right, Y up, Z forward, and positive angles turn clockwise
    /// when looking along the axis.
    /// </summary>
    public static class HoverFlight
    {
        private const float DegreesToRadians = MathF.PI / 180f;

        /// <summary>
        /// Moves the velocity towards the one asked for. Both lie within the maximum speed and each
        /// tick goes at most all the way, so thrust alone can never exceed that speed. Only a Dash can,
        /// for a moment.
        /// </summary>
        /// <param name="fallSpeed">
        /// The downward speed that relit Engines still have to stop. It is updated for the next tick.
        /// </param>
        public static Vector3 LinearAcceleration(
            in ShipInput input, Quaternion rotation, Vector3 velocity, ref float fallSpeed,
            FlightTuning tuning, float tickSeconds)
        {
            var wanted = SteeredDirection(input, rotation) * tuning.MaxSpeed;
            // Between the two for a partly pushed stick, so there is no jump when it is released.
            var limit = tuning.Braking + (tuning.Acceleration - tuning.Braking) * input.Move.Length();

            // The floor, for instance, may have stopped the fall already.
            var fall = Math.Clamp(-velocity.Y, 0f, fallSpeed);
            fallSpeed = MathF.Max(0f, fall - tuning.FallRecovery * tickSeconds);
            if (fall > 0f)
            {
                // Thrust works as if the Ship was not falling, so it stays just as sharp. It may add
                // to the fall, but never helps to stop it.
                velocity.Y += fall;
                wanted.Y = MathF.Min(0f, wanted.Y + fallSpeed);
            }
            return KeepDash(velocity, Approach(velocity, wanted, tuning.MoveResponse, limit, tickSeconds), tuning, tickSeconds)
                + Vector3.UnitY * ((fall - fallSpeed) / tickSeconds);
        }

        /// <summary>
        /// Normal thrust would erase a Dash almost at once. So above the maximum speed it may turn the
        /// Ship as usual, but the speed itself only fades at its own pace.
        /// </summary>
        private static Vector3 KeepDash(Vector3 velocity, Vector3 acceleration, FlightTuning tuning, float tickSeconds)
        {
            var leastSpeed = velocity.Length() - tuning.DashFade * tickSeconds;
            var next = velocity + acceleration * tickSeconds;
            var nextSpeed = next.Length();
            if (leastSpeed <= tuning.MaxSpeed || nextSpeed >= leastSpeed)
                return acceleration;
            return (next * (leastSpeed / nextSpeed) - velocity) / tickSeconds;
        }

        /// <summary>The way the player steers, in world space, with a length of at most 1.</summary>
        public static Vector3 SteeredDirection(in ShipInput input, Quaternion rotation)
        {
            var horizontalInput = new Vector3(input.Move.X, 0f, input.Move.Z);
            // Sideways and forward follow the Ship; vertical follows the world, like the camera.
            return LimitLength(Vector3.Transform(horizontalInput, rotation) + Vector3.UnitY * input.Move.Y, 1f);
        }

        /// <summary>
        /// Yaw turns around the world's up and pitch around the Ship's right, up to a maximum pitch.
        /// Any roll, for instance after touching a wall, is levelled out.
        /// </summary>
        public static Vector3 AngularAcceleration(
            in ShipInput input, Quaternion rotation, Vector3 angularVelocity, FlightTuning tuning, float tickSeconds)
        {
            var forward = Vector3.Transform(Vector3.UnitZ, rotation);
            var up = Vector3.Transform(Vector3.UnitY, rotation);
            var right = Vector3.Transform(Vector3.UnitX, rotation);

            var maxPitch = tuning.MaxPitch * DegreesToRadians;
            var pitch = MathF.Asin(Math.Clamp(forward.Y, -1f, 1f));
            var pitchSpeed = tuning.PitchSpeed * DegreesToRadians;
            // Slow down on the way to the limit, and come back when pushed beyond it.
            var wantedPitchSpeed = Math.Clamp(
                input.Pitch * pitchSpeed,
                (-maxPitch - pitch) * tuning.LevelingResponse,
                (maxPitch - pitch) * tuning.LevelingResponse);

            // How far the right wing is above (positive) or below the horizon.
            var roll = MathF.Atan2(right.Y, up.Y);

            var wanted =
                Vector3.UnitY * (input.Yaw * tuning.YawSpeed * DegreesToRadians)
                - right * wantedPitchSpeed
                - forward * (roll * tuning.LevelingResponse);

            return Approach(
                angularVelocity, wanted, tuning.TurnResponse,
                tuning.TurnAcceleration * DegreesToRadians, tickSeconds);
        }

        private static Vector3 Approach(
            Vector3 current, Vector3 wanted, float response, float maxAcceleration, float tickSeconds)
        {
            var responsePerTick = MathF.Min(response, 1f / tickSeconds);
            return LimitLength((wanted - current) * responsePerTick, maxAcceleration);
        }

        private static Vector3 LimitLength(Vector3 value, float max)
        {
            var length = value.Length();
            return length > max ? value * (max / length) : value;
        }
    }
}
