using System.Numerics;

namespace Afterburn.Rules
{
    public static class Dash
    {
        /// <summary>
        /// The speed to add at once, in world space. It is the same in any situation: how long it lasts
        /// is up to the way the Ship flies, and to KeptSpeed.
        /// </summary>
        /// <param name="input">Its Move is the steered direction, as the flight model understands it.</param>
        public static Vector3 Push(in ShipInput input, Quaternion rotation, DashTuning tuning)
        {
            // Below this, rounding would decide the direction.
            const float shortest = 1e-3f;
            var steered = HoverFlight.SteeredDirection(input, rotation);
            // What counts is how far the player steers. With the nose down, forward and up almost cancel
            // each other out, and what is left is still the direction asked for.
            var direction = input.Move.Length() >= tuning.LeastSteering && steered.Length() > shortest
                ? Vector3.Normalize(steered)
                : Vector3.Transform(Vector3.UnitZ, rotation);
            return direction * tuning.Speed;
        }
    }
}
