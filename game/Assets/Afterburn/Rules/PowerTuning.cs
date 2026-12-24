using System;

namespace Afterburn.Rules
{
    /// <summary>A push that throws every opponent nearby away. It does no damage: the walls do.</summary>
    [Serializable]
    public sealed class ForceFieldTuning
    {
        /// <summary>In metres. Nothing happens beyond it.</summary>
        public float Range;

        /// <summary>The speed it adds to an opponent right next to the Ship. It drops evenly to 0 at the Range.</summary>
        public float Speed;

        /// <summary>
        /// For how long the Engines of whoever it throws answer weakly. Otherwise a flight model with a strong grip
        /// would take the push away before anyone feels it.
        /// </summary>
        public float LooseSeconds;

        /// <summary>What is left of these Engines meanwhile, from 0 to 1.</summary>
        public float LooseEngines;

        /// <summary>In seconds, from one use to the next.</summary>
        public float Cooldown;

        /// <summary>Explains the first value that would break the Force Field, or returns null.</summary>
        public string FindProblem()
        {
            if (!(Range > 0f && float.IsFinite(Range) && Speed > 0f && float.IsFinite(Speed)))
                return "The Force Field's Range and Speed must be above 0.";
            if (!(LooseSeconds >= 0f && LooseSeconds <= 60f && LooseEngines >= 0f && LooseEngines <= 1f))
                return "The Force Field's LooseSeconds must be from 0 to 60, and its LooseEngines from 0 to 1.";
            return Cooldown >= 0f && Cooldown <= 60f ? null : "The Force Field's Cooldown must be from 0 to 60.";
        }
    }

    /// <summary>A hook for the opponent ahead, who is then pulled towards the Ship for a moment.</summary>
    [Serializable]
    public sealed class GrappleTuning
    {
        /// <summary>In metres.</summary>
        public float Range;

        /// <summary>How far from the nose of the Ship the opponent may be, in degrees.</summary>
        public float AimAngle;

        /// <summary>How long it holds an opponent.</summary>
        public float Seconds;

        /// <summary>In metres per second squared, as long as the opponent comes nearer more slowly than Speed.</summary>
        public float Pull;
        public float Speed;

        /// <summary>What is left of the Engines of an opponent on the hook, from 0 to 1.</summary>
        public float HeldEngines;

        /// <summary>It lets go of an opponent who is this near, in metres.</summary>
        public float LetGoDistance;

        /// <summary>In seconds, from one hit to the next throw.</summary>
        public float Cooldown;

        /// <summary>In seconds, from a throw that caught nobody to the next one.</summary>
        public float MissCooldown;

        /// <summary>Explains the first value that would break the hook, or returns null.</summary>
        public string FindProblem()
        {
            if (!(LetGoDistance > 0f && Range > LetGoDistance && float.IsFinite(Range)))
                return "The Grapple's LetGoDistance must be above 0, and its Range above that.";
            if (!(AimAngle > 0f && AimAngle <= 90f))
                return "The Grapple's AimAngle must be above 0 and at most 90.";
            if (!(Pull > 0f && float.IsFinite(Pull) && Speed > 0f && float.IsFinite(Speed)))
                return "The Grapple's Pull and Speed must be above 0.";
            if (!(HeldEngines >= 0f && HeldEngines <= 1f))
                return "The Grapple's HeldEngines must be from 0 to 1.";
            if (!(Seconds > 0f && Cooldown >= Seconds && Cooldown <= 60f && MissCooldown >= 0f && MissCooldown <= 60f))
                return "The Grapple's Seconds must be above 0 and at most its Cooldown, and both cooldowns at most 60.";
            return null;
        }
    }
}
