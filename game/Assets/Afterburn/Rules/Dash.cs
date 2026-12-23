using System.Numerics;

namespace Afterburn.Rules
{
    public static class Dash
    {
        /// <summary>
        /// The speed to add at once, in world space. It is the same in any situation: how long it lasts
        /// is up to the way the Ship flies.
        /// </summary>
        public static Vector3 Push(in ShipInput input, Quaternion rotation, DashTuning tuning)
        {
            var steered = HoverFlight.SteeredDirection(input, rotation);
            var direction = steered.Length() >= tuning.LeastSteering
                ? Vector3.Normalize(steered)
                : Vector3.Transform(Vector3.UnitZ, rotation);
            return direction * tuning.Speed;
        }
    }
}
