using System;
using System.Numerics;

namespace Afterburn.Rules
{
    /// <summary>
    /// What becomes of the speed of a Dash above a flight model's MaxSpeed. As with supersonic in Rocket
    /// League, thrust adds nothing to it, but pushing on keeps it. It is the same rule in every flight model
    /// that has a DashKept. The speed of a fall is never kept, or each dive would leave the Ship faster.
    /// </summary>
    public static class KeptSpeed
    {
        /// <summary>Rounding alone can take a Ship under thrust this far above its maximum speed.</summary>
        internal const float Rounding = 0.01f;

        /// <summary>
        /// The speed to give back to a Ship that its flight model slows down. It never adds to the speed at
        /// the start of the tick, and never takes any away, so it cannot stop a fall sooner either.
        /// </summary>
        /// <param name="velocity">At the start of the tick, with the push of a Dash used in it.</param>
        /// <param name="next">At its end, as the flight model has it when nothing is kept.</param>
        /// <param name="push">
        /// How hard the player pushes along the movement, from 1 through 0, which is letting go, to -1, fully
        /// against it. Against it, less and less is given back, so that the brakes work as at any speed.
        /// </param>
        /// <param name="kept">The DashKept of the flight model.</param>
        /// <param name="dashSpeedLeft">From the ShipMotion: the most that may be kept.</param>
        /// <param name="turnGrip">How many times less a turn costs than Turning says.</param>
        public static Vector3 Correction(
            Vector3 velocity, Vector3 next, float push, float kept, float dashSpeedLeft, float maxSpeed,
            KeptSpeedTuning tuning, float tickSeconds, float turnGrip = 1f)
        {
            var speed = velocity.Length();
            var nextSpeed = next.Length();
            if (MathF.Min(speed, dashSpeedLeft) <= maxSpeed + Rounding || nextSpeed == 0f)
                return Vector3.Zero;

            var direction = next / nextSpeed;
            // In radians per second. For the small angle of one tick, this distance is the angle.
            var turning = Vector3.Distance(velocity / speed, direction) / tickSeconds;
            var loss = tuning.LettingGo * (1f - MathF.Max(0f, push))
                + tuning.Turning * turning * turning * speed / turnGrip;
            var keptSpeed = MathF.Max(maxSpeed, MathF.Min(dashSpeedLeft, speed - loss * tickSeconds));
            var share = kept * (1f + MathF.Min(0f, push));
            return direction * (share * MathF.Max(0f, keptSpeed - nextSpeed));
        }
    }

    /// <summary>What a Ship loses of the speed that it keeps. It is the same in every flight model.</summary>
    [Serializable]
    public sealed class KeptSpeedTuning
    {
        /// <summary>
        /// Per second squared, for a player who lets go. A partly pushed trigger or a push to the side loses
        /// its share of it.
        /// </summary>
        public float LettingGo;

        /// <summary>
        /// The share of the speed lost per second in a turn of one radian per second. A turn twice as sharp
        /// costs four times as much per second, so gentle steering is nearly free.
        /// </summary>
        public float Turning;

        /// <summary>Explains the first value that would break the rule, or returns null.</summary>
        public string FindProblem()
        {
            if (!(LettingGo > 0f && float.IsFinite(LettingGo)))
                return "The KeptSpeed's LettingGo must be above 0, or a released Ship would never slow down.";
            if (!(Turning >= 0f && float.IsFinite(Turning)))
                return "The KeptSpeed's Turning must be at least 0.";
            return null;
        }
    }
}
