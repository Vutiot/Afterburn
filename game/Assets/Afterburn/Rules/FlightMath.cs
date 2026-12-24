using System;
using System.Numerics;

namespace Afterburn.Rules
{
    /// <summary>What several flight models have in common.</summary>
    internal static class FlightMath
    {
        public const float DegreesToRadians = MathF.PI / 180f;

        public static Vector3 LimitLength(Vector3 value, float max)
        {
            var length = value.Length();
            return length > max ? value * (max / length) : value;
        }

        /// <summary>
        /// Adds thrust to a velocity without going beyond a speed. A Ship that is faster already can still
        /// be turned or slowed down, but gets no faster.
        /// </summary>
        public static Vector3 Push(Vector3 velocity, Vector3 change, float maxSpeed) =>
            LimitLength(velocity + change, MathF.Max(maxSpeed, velocity.Length()));

        /// <summary>Slows down by at most the given amount, and never below a speed.</summary>
        public static Vector3 SlowTo(Vector3 velocity, float maxSpeed, float most) =>
            LimitLength(velocity, MathF.Max(maxSpeed, velocity.Length() - most));

        /// <summary>
        /// How much of a push goes along a movement, and below 0 how much of it goes against. 0 for a Ship
        /// that stands still.
        /// </summary>
        public static float Along(Vector3 push, Vector3 velocity)
        {
            var speed = velocity.Length();
            return speed > 0f ? Vector3.Dot(push, velocity) / speed : 0f;
        }

        /// <summary>
        /// The share of a difference that one tick takes away when it shrinks smoothly: about two thirds
        /// of it are gone after the given seconds, whatever the tick rate.
        /// </summary>
        public static float ShareClosed(float tickSeconds, float seconds) => 1f - MathF.Exp(-tickSeconds / seconds);

        /// <summary>
        /// How many times stronger the grip is for how fast the nose turns now. What a turn costs grows with the
        /// square of that, and so does this. It is at least 1, so a slow turn or none, as in a Dash to the side,
        /// is the same with any grip of a full turn.
        /// </summary>
        /// <param name="inFullTurn">The grip of a turn at full speed.</param>
        /// <param name="turning">In radians per second.</param>
        /// <param name="fullTurn">In degrees per second.</param>
        public static float TurnGrip(float inFullTurn, float turning, float fullTurn)
        {
            var share = MathF.Min(1f, turning / (fullTurn * DegreesToRadians));
            return MathF.Max(1f, inFullTurn * share * share);
        }

        /// <summary>
        /// The turning to aim for in a Ship that stays upright. Yaw turns around the world's up and pitch
        /// around the Ship's right, up to a maximum pitch. Any roll, for instance after touching a wall, is
        /// levelled out. Speeds and angles are in degrees, the result in radians per second.
        /// </summary>
        public static Vector3 LevelTurn(
            float yaw, float pitchInput, Quaternion rotation, float yawSpeed, float fullPitchSpeed, float highestPitch,
            float levelingResponse)
        {
            var forward = Vector3.Transform(Vector3.UnitZ, rotation);
            var up = Vector3.Transform(Vector3.UnitY, rotation);
            var right = Vector3.Transform(Vector3.UnitX, rotation);

            var maxPitch = highestPitch * DegreesToRadians;
            var pitch = MathF.Asin(Math.Clamp(forward.Y, -1f, 1f));
            var pitchSpeed = fullPitchSpeed * DegreesToRadians;
            // Slow down on the way to the limit, and come back when pushed beyond it.
            var wantedPitchSpeed = Math.Clamp(
                pitchInput * pitchSpeed,
                (-maxPitch - pitch) * levelingResponse,
                (maxPitch - pitch) * levelingResponse);

            // How far the right wing is above (positive) or below the horizon.
            var roll = MathF.Atan2(right.Y, up.Y);

            return Vector3.UnitY * (yaw * yawSpeed * DegreesToRadians)
                - right * wantedPitchSpeed
                - forward * (roll * levelingResponse);
        }
    }
}
