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
        public CameraTuning Camera = new CameraTuning();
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

        public float YawSpeed;
        public float PitchSpeed;
        public float MaxPitch;
        public float TurnAcceleration;
        public float TurnResponse;
        public float LevelingResponse;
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

    /// <summary>Presentation only: how devices become a ShipInput.</summary>
    [Serializable]
    public sealed class ControlsTuning
    {
        public float MouseDegreesPerPixel;
        public bool InvertPitch;
    }
}
