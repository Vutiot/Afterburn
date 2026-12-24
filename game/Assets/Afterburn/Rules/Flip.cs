using System;
using System.Numerics;

namespace Afterburn.Rules
{
    /// <summary>
    /// One full turn of a Ship around one of its own axes. It leads back to the rotation where it began,
    /// whatever happens to the Ship on the way, but without the roll that only came from choosing its direction.
    /// </summary>
    public readonly struct Flip
    {
        /// <summary>The rotation where it ends.</summary>
        public readonly Quaternion Home;

        // As seen from the Ship: X is its right and Z its nose.
        private readonly Vector3 axis;
        private readonly float rolled;

        /// <param name="steering">
        /// Its Move is the direction: the nose goes down first to the front and up first to the back, and to a
        /// side the Ship rolls. The strongest one counts, and without any it is the front. Two keys are equally
        /// strong, and then the side counts, because the ones to the front and back also push and brake.
        /// </param>
        /// <param name="leastSteering">How far the player must steer to choose, from 0 to 1.</param>
        /// <param name="rolled">What to take back of the roll until now, around the nose, in radians.</param>
        public Flip(in ShipInput steering, Quaternion rotation, float leastSteering, float rolled = 0f)
        {
            Home = rotation * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -rolled);
            this.rolled = rolled;
            var (side, front) = (steering.Move.X, steering.Move.Z);
            if (MathF.Abs(side) >= MathF.Abs(front) && MathF.Abs(side) >= leastSteering)
                axis = side > 0f ? -Vector3.UnitZ : Vector3.UnitZ;
            else
                axis = front <= -leastSteering ? -Vector3.UnitX : Vector3.UnitX;
        }

        /// <summary>Where the Ship should be turned to. It begins and ends softly.</summary>
        /// <param name="share">How much of its time is over, from 0 to 1.</param>
        public Quaternion At(float share)
        {
            share = Math.Clamp(share, 0f, 1f);
            var turned = share * share * (3f - 2f * share);
            return Home * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, rolled * (1f - turned))
                * Quaternion.CreateFromAxisAngle(axis, turned * 2f * MathF.PI);
        }
    }
}
