using System;

namespace Afterburn.Rules
{
    /// <summary>
    /// Every tunable value of the game, as plain data. The values live in the GameTuning asset;
    /// this class deliberately has no defaults, so there is only one place to look.
    /// </summary>
    [Serializable]
    public sealed class GameTuningData
    {
        public int TicksPerSecond;
        public FlightTuning Flight = new FlightTuning();
        public LeanTuning Lean = new LeanTuning();
        public CameraTuning Camera = new CameraTuning();
        public DisplayTuning Display = new DisplayTuning();
        public ControlsTuning Controls = new ControlsTuning();
    }

    /// <summary>Metres, seconds and degrees. "Response" is how eagerly an error is corrected, per second.</summary>
    [Serializable]
    public sealed class FlightTuning
    {
        public float MaxSpeed;
        public float Acceleration;
        public float Braking;
        public float MoveResponse;

        /// <summary>How fast a Ship gathers speed downward with its Engines off, per second squared.</summary>
        public float Gravity;

        /// <summary>
        /// How fast relit Engines stop a fall, per second squared. Hover thrust is far stronger and never
        /// does it, or falling would carry no risk.
        /// </summary>
        public float FallRecovery;

        public float YawSpeed;
        public float PitchSpeed;
        public float MaxPitch;
        public float TurnAcceleration;
        public float TurnResponse;
        public float LevelingResponse;

        /// <summary>How hard the Ship is to spin in a collision. 1 is a plain solid box; 5 is five times harder.</summary>
        public float SpinResistance;

        /// <summary>Explains the first value that would make flight unstable, or returns null.</summary>
        public string FindProblem()
        {
            // At 90 degrees the heading is lost, so the limit must leave some room.
            const float highestSafePitch = 85f;
            // Below this ratio the Ship swings past the angle it is returning to.
            const float lowestSafeResponseRatio = 2f;

            if (!(MaxSpeed > 0f && Acceleration > 0f && Braking > 0f && MoveResponse > 0f))
                return "MaxSpeed, Acceleration, Braking and MoveResponse must be above 0.";
            if (!(Gravity > 0f && FallRecovery > 0f))
                return "Gravity and FallRecovery must be above 0.";
            if (!(YawSpeed > 0f && PitchSpeed > 0f && TurnAcceleration > 0f && LevelingResponse > 0f))
                return "YawSpeed, PitchSpeed, TurnAcceleration and LevelingResponse must be above 0.";
            if (!(MaxPitch > 0f && MaxPitch <= highestSafePitch))
                return $"MaxPitch must be above 0 and at most {highestSafePitch}.";
            if (!(TurnResponse >= lowestSafeResponseRatio * LevelingResponse))
                return $"TurnResponse must be at least {lowestSafeResponseRatio} times LevelingResponse.";
            if (!(SpinResistance >= 1f))
                return "SpinResistance must be at least 1.";
            return null;
        }
    }

    /// <summary>Presentation only: how far the visible Ship leans, in degrees. Its real rotation stays level.</summary>
    [Serializable]
    public sealed class LeanTuning
    {
        public float TurnAngle;
        public float StrafeAngle;
        public float Response;
    }

    /// <summary>Presentation only: the simulation never reads this.</summary>
    [Serializable]
    public sealed class CameraTuning
    {
        public float Distance;
        public float Height;
        public float LookAhead;
        public float FieldOfView;
        public float FollowResponse;
    }

    /// <summary>Presentation only: the text on the screen.</summary>
    [Serializable]
    public sealed class DisplayTuning
    {
        /// <summary>As a share of the screen's height, so it reads the same on any screen.</summary>
        public float TextHeight;
    }

    /// <summary>Presentation only: how devices become a ShipInput.</summary>
    [Serializable]
    public sealed class ControlsTuning
    {
        public float MouseDegreesPerPixel;
        public float MouseCarrySeconds;
        public bool InvertPitch;
    }
}
