using System;

namespace Afterburn.Rules
{
    /// <summary>What an impact does to a Ship in a match. Speeds are into the surface, in metres per second.</summary>
    [Serializable]
    public sealed class HullTuning
    {
        /// <summary>A wall does no damage up to this speed, so grazing and bumping are harmless.</summary>
        public float HarmlessSpeed;

        /// <summary>A wall destroys a full Hull from this speed. In between, damage grows evenly.</summary>
        public float DeadlySpeed;

        /// <summary>The floor of an arena does nothing up to this speed, and destroys any Ship above it.</summary>
        public float SafeFloorSpeed;

        /// <summary>From the destruction of a Ship to its return.</summary>
        public float ReturnSeconds;

        /// <summary>Explains the first value that would break the game, or returns null.</summary>
        public string FindProblem()
        {
            if (!(HarmlessSpeed >= 0f && DeadlySpeed > HarmlessSpeed && float.IsFinite(DeadlySpeed)))
                return "The Hull's HarmlessSpeed must be at least 0, and its DeadlySpeed above that.";
            if (!(SafeFloorSpeed >= 0f && float.IsFinite(SafeFloorSpeed)))
                return "The Hull's SafeFloorSpeed must be at least 0.";
            if (!(ReturnSeconds >= 0f && ReturnSeconds <= 60f))
                return "The Hull's ReturnSeconds must be from 0 to 60.";
            return null;
        }
    }
}
