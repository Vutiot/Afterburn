using System.Numerics;

namespace Afterburn.Rules
{
    /// <summary>
    /// One way to fly: it turns a ShipInput into accelerations, and the simulation applies them. It has no
    /// state of its own. What it must remember about a Ship is in the FlightMemory.
    /// </summary>
    public interface IFlightModel
    {
        /// <summary>Its own values in the game's tuning.</summary>
        FlightModelTuning Tuning(GameTuningData tuning);

        /// <summary>
        /// What to remember when the Engines relight, or when a Ship starts to fly this way in the middle
        /// of any movement.
        /// </summary>
        FlightMemory Start(Vector3 velocity, GameTuningData tuning);

        /// <summary>With the Engines on. Without them only gravity acts, and this is not called.</summary>
        Vector3 LinearAcceleration(
            in ShipInput input, in ShipMotion ship, ref FlightMemory memory, GameTuningData tuning, float tickSeconds);

        /// <summary>With or without the Engines.</summary>
        Vector3 AngularAcceleration(in ShipInput input, in ShipMotion ship, GameTuningData tuning, float tickSeconds);

        /// <summary>The direction the player gives a Dash, as the Move of a ShipInput.</summary>
        ShipInput DashSteering(in ShipInput input);

        /// <summary>
        /// How far a full stick turns the Ship at this speed: yaw and pitch, in degrees per second.
        /// </summary>
        Vector2 TurnSpeed(float speed, GameTuningData tuning);
    }

    /// <summary>What a flight model knows about a Ship in one tick.</summary>
    public readonly struct ShipMotion
    {
        public readonly Quaternion Rotation;

        /// <summary>With the push of a Dash used in this tick.</summary>
        public readonly Vector3 Velocity;
        public readonly Vector3 AngularVelocity;

        /// <summary>True only in the tick of a Dash.</summary>
        public readonly bool Dashed;

        /// <summary>What MatchState says is left of the speed of its Dashes, for KeptSpeed.</summary>
        public readonly float DashSpeedLeft;

        /// <summary>For Rocket: where a flip turns the Ship by the end of this tick. Null without a flip.</summary>
        public readonly Quaternion? FlipRotation;

        /// <summary>For Rocket: since the player last asked the Ship to turn.</summary>
        public readonly float SteadySeconds;

        /// <summary>For Rocket: how long the whole flip takes.</summary>
        public readonly float FlipSeconds;

        public ShipMotion(
            Quaternion rotation, Vector3 velocity, Vector3 angularVelocity, bool dashed, float dashSpeedLeft,
            Quaternion? flipRotation = null, float steadySeconds = 0f, float flipSeconds = 0f)
        {
            Rotation = rotation;
            Velocity = velocity;
            AngularVelocity = angularVelocity;
            Dashed = dashed;
            DashSpeedLeft = dashSpeedLeft;
            FlipRotation = flipRotation;
            SteadySeconds = steadySeconds;
            FlipSeconds = flipSeconds;
        }
    }

    /// <summary>What a flight model remembers about a Ship from one tick to the next.</summary>
    public struct FlightMemory
    {
        /// <summary>For Hover and Rocket: the downward speed that relit Engines still have to stop.</summary>
        public float FallSpeed;

        /// <summary>For GripDrift: how long it takes until the Ship has its full grip again.</summary>
        public float SlideSeconds;

        /// <summary>How hard the Engines pushed in the last tick, from 0 to 1. Only shown, never used to fly.</summary>
        public float Thrust;

        /// <summary>For GripDrift: whether the Ship drifted in the last tick. Only shown, never used to fly.</summary>
        public bool Drifting;
    }
}
