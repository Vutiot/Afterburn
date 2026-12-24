using System;

namespace Afterburn.Rules
{
    /// <summary>The only place that turns an impact into damage.</summary>
    public static class ImpactResolver
    {
        /// <summary>The same impact always does the same damage. 1 is a full Hull, and 0 is harmless.</summary>
        /// <param name="speed">Into the surface, just before contact.</param>
        /// <param name="floor">Whether it is the deadly floor of the arena.</param>
        public static float Damage(float speed, bool floor, HullTuning tuning)
        {
            if (floor)
                return speed > tuning.SafeFloorSpeed ? 1f : 0f;
            return Math.Clamp((speed - tuning.HarmlessSpeed) / (tuning.DeadlySpeed - tuning.HarmlessSpeed), 0f, 1f);
        }
    }
}
