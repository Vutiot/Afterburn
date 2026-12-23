using System;
using System.Numerics;

namespace Afterburn.Rules
{
    /// <summary>
    /// The fastest a Ship may go by any means: thrust, Dashes that add up, or a fall. It is the same in
    /// every flight model, and the only thing that limits a fall.
    /// </summary>
    public static class SpeedLimit
    {
        /// <summary>
        /// The speed to add so that the forces of a tick do not take the Ship above the limit. The
        /// direction stays the one those forces give.
        /// </summary>
        /// <param name="change">What the forces of this tick add to the velocity.</param>
        /// <param name="slowing">How much speed a Ship that is above the limit already loses in this tick.</param>
        public static Vector3 Correction(Vector3 velocity, Vector3 change, float limit, float slowing)
        {
            var next = velocity + change;
            return FlightMath.LimitLength(next, MathF.Max(limit, velocity.Length() - slowing)) - next;
        }
    }
}
