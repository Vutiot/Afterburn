using System;

namespace Afterburn.Rules
{
    /// <summary>
    /// When a Ship counts as supersonic, in metres per second. It changes nothing in how the Ship flies. It
    /// holds a little below the speed where it starts, so it does not flicker in a gentle turn.
    /// </summary>
    [Serializable]
    public sealed class SupersonicTuning
    {
        public float From;

        /// <summary>It ends at once below this speed.</summary>
        public float Until;

        /// <summary>It ends after this long between the two speeds.</summary>
        public float HoldSeconds;

        /// <summary>Explains the first value that would break the rule, or returns null.</summary>
        public string FindProblem()
        {
            if (!(Until > 0f && From >= Until && float.IsFinite(From)))
                return "Supersonic's Until must be above 0 and at most From.";
            if (!(HoldSeconds >= 0f && float.IsFinite(HoldSeconds)))
                return "Supersonic's HoldSeconds must be at least 0.";
            return null;
        }
    }
}
