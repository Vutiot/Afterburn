using System;
using System.Linq;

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

        /// <summary>
        /// The highest speed any force may give a Ship, in every flight model and even in a fall. Without
        /// it, a Ship that keeps the speed of a Dash gets faster with each one. It leaves room for a single
        /// Dash at the maximum speed. 0 means no limit. Provisional: Al has yet to decide whether to keep it.
        /// </summary>
        public float SpeedLimit;
        public FlightTuning Flight = new FlightTuning();

        // Experimental flight models, to compare with the one above.
        public SixAxisTuning SixAxis = new SixAxisTuning();
        public RocketTuning Rocket = new RocketTuning();
        public GripDriftTuning GripDrift = new GripDriftTuning();
        public DashTuning Dash = new DashTuning();
        public KeptSpeedTuning KeptSpeed = new KeptSpeedTuning();
        public SupersonicTuning Supersonic = new SupersonicTuning();
        public LeanTuning Lean = new LeanTuning();
        public CameraTuning Camera = new CameraTuning();
        public DashEffectTuning DashEffect = new DashEffectTuning();
        public SupersonicEffectTuning SupersonicEffect = new SupersonicEffectTuning();
        public FlameTuning Flames = new FlameTuning();
        public DisplayTuning Display = new DisplayTuning();
        public ControlsTuning Controls = new ControlsTuning();
        public HullTuning Hull = new HullTuning();
        public RoundTuning Round = new RoundTuning();
        public ForceFieldTuning ForceField = new ForceFieldTuning();
        public GrappleTuning Grapple = new GrappleTuning();
        public NetworkTuning Network = new NetworkTuning();

        /// <summary>
        /// Goes up with every change in the Inspector while a game runs, because the game flies with a copy. It is
        /// not a value of the game, so the asset does not have it.
        /// </summary>
        [NonSerialized] public int Changes;

        /// <summary>Explains the first value that would break the game, or returns null.</summary>
        public string FindProblem()
        {
            if (TicksPerSecond <= 0)
                return "TicksPerSecond must be above 0.";
            foreach (var model in FlightModels.All)
            {
                var problem = model.Tuning(this).FindProblem(TicksPerSecond);
                if (problem != null)
                    return $"{model.Tuning(this).GetType().Name}: {problem}";
            }
            var topSpeed = FlightModels.All.Max(model => model.Tuning(this).MaxSpeed);
            if (!(SpeedLimit == 0f || SpeedLimit >= topSpeed && float.IsFinite(SpeedLimit)))
                return $"SpeedLimit must be 0 for no limit, or at least {topSpeed}, the highest MaxSpeed.";
            return Dash.FindProblem() ?? KeptSpeed.FindProblem() ?? Supersonic.FindProblem()
                ?? Camera.FindProblem() ?? SupersonicEffect.FindProblem() ?? Controls.FindProblem()
                ?? Hull.FindProblem() ?? Round.FindProblem() ?? ForceField.FindProblem()
                ?? Grapple.FindProblem() ?? Network.FindProblem();
        }
    }

    /// <summary>What every flight model needs. The rest depends on the way it flies.</summary>
    [Serializable]
    public abstract class FlightModelTuning
    {
        /// <summary>At 90 degrees the heading is lost, so the limit must leave some room.</summary>
        protected const float HighestSafePitch = 85f;

        /// <summary>Below this ratio the Ship swings past the angle it is returning to.</summary>
        protected const float LowestSafeResponseRatio = 2f;

        /// <summary>Thrust alone never goes beyond it.</summary>
        public float MaxSpeed;

        /// <summary>Explains the first value that would make flight unstable, or returns null.</summary>
        /// <param name="ticksPerSecond">By default, only the values themselves are checked.</param>
        public abstract string FindProblem(float ticksPerSecond = float.PositiveInfinity);

        /// <summary>For a Ship that stays upright and answers smoothly, in TurnSeconds.</summary>
        protected static string FindTurnProblem(
            float yawSpeed, float pitchSpeed, float maxPitch, float turnSeconds, float levelingResponse,
            float ticksPerSecond)
        {
            if (!AllAboveZero(yawSpeed, pitchSpeed, turnSeconds, levelingResponse))
                return "YawSpeed, PitchSpeed, TurnSeconds and LevelingResponse must be above 0.";
            if (!(maxPitch > 0f && maxPitch <= HighestSafePitch))
                return $"MaxPitch must be above 0 and at most {HighestSafePitch}.";
            if (!(MathF.Min(1f / turnSeconds, ticksPerSecond) >= LowestSafeResponseRatio * levelingResponse))
                return $"LevelingResponse must be at most 1 / ({LowestSafeResponseRatio} x TurnSeconds), "
                    + $"and at most TicksPerSecond / {LowestSafeResponseRatio}.";
            return null;
        }

        protected static string FindDashKeptProblem(float dashKept) =>
            dashKept >= 0f && dashKept <= 1f ? null : "DashKept must be from 0 to 1.";

        protected static bool AllAboveZero(params float[] values) =>
            values.All(value => value > 0f && float.IsFinite(value));
    }

    /// <summary>
    /// For HoverFlight. Metres, seconds and degrees. "Response" is how eagerly an error is corrected, per second.
    /// </summary>
    [Serializable]
    public sealed class FlightTuning : FlightModelTuning
    {
        public float Acceleration;
        public float Braking;
        public float MoveResponse;

        /// <summary>
        /// How fast speed above MaxSpeed fades when none is kept, per second squared. A Dash is only felt when
        /// this is much weaker than normal thrust.
        /// </summary>
        public float DashFade;

        /// <summary>
        /// How much of the speed of a Dash the player keeps by steering along the movement. At 1 it stays, at 0
        /// it fades by itself, and at 0.5 it fades half as fast.
        /// </summary>
        public float DashKept;

        /// <summary>
        /// How fast a Ship gathers speed downward with its Engines off, per second squared, in every flight model.
        /// </summary>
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

        /// <summary>
        /// How hard the Ship is to spin in a collision, in every flight model. 1 is a plain solid box; 5 is
        /// five times harder.
        /// </summary>
        public float SpinResistance;

        public override string FindProblem(float ticksPerSecond = float.PositiveInfinity)
        {
            if (!AllAboveZero(MaxSpeed, Acceleration, Braking, MoveResponse))
                return "MaxSpeed, Acceleration, Braking and MoveResponse must be above 0.";
            if (!AllAboveZero(DashFade))
                return "DashFade must be above 0, or a Ship would never return to MaxSpeed.";
            if (!AllAboveZero(Gravity, FallRecovery))
                return "Gravity and FallRecovery must be above 0.";
            if (!AllAboveZero(YawSpeed, PitchSpeed, TurnAcceleration, TurnResponse, LevelingResponse))
                return "YawSpeed, PitchSpeed, TurnAcceleration, TurnResponse and LevelingResponse must be above 0.";
            if (!(MaxPitch > 0f && MaxPitch <= HighestSafePitch))
                return $"MaxPitch must be above 0 and at most {HighestSafePitch}.";
            // However high the response, a tick corrects at most the whole error.
            if (!(MathF.Min(TurnResponse, ticksPerSecond) >= LowestSafeResponseRatio * LevelingResponse))
                return $"TurnResponse and TicksPerSecond must be at least {LowestSafeResponseRatio} times LevelingResponse.";
            // Weaker, it could not stop the nose at MaxPitch, and the Ship would flip over.
            if (!(TurnAcceleration >= LowestSafeResponseRatio * PitchSpeed * LevelingResponse))
                return $"TurnAcceleration must be at least {LowestSafeResponseRatio} x PitchSpeed x LevelingResponse.";
            if (!(SpinResistance >= 1f && float.IsFinite(SpinResistance)))
                return "SpinResistance must be at least 1.";
            return FindDashKeptProblem(DashKept);
        }
    }

    /// <summary>The Dash is the same for every Ship, however it flies.</summary>
    [Serializable]
    public sealed class DashTuning
    {
        /// <summary>The speed a Dash adds in its direction, whatever the speed of the Ship.</summary>
        public float Speed;

        /// <summary>In seconds, from one Dash to the next.</summary>
        public float Cooldown;

        /// <summary>
        /// How far the player must steer to choose the direction, from 0 to 1. Below it, for instance with
        /// a finger resting on a trigger, the Dash goes forward.
        /// </summary>
        public float LeastSteering;

        /// <summary>Explains the first value that would break the Dash, or returns null.</summary>
        public string FindProblem()
        {
            if (!(Speed > 0f && float.IsFinite(Speed)))
                return "The Dash's Speed must be above 0.";
            if (!(Cooldown >= 0f && float.IsFinite(Cooldown)))
                return "The Dash's Cooldown must be at least 0.";
            // At 0 there would be no direction to use when the player does not steer.
            if (!(LeastSteering > 0f && LeastSteering <= 1f))
                return "The Dash's LeastSteering must be above 0 and at most 1.";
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

        /// <summary>How eagerly the horizon becomes level again after a loop, per second.</summary>
        public float LevelingResponse;

        /// <summary>The horizon waits while the nose turns this fast, in degrees per second, as in a loop.</summary>
        public float LoopTurnSpeed;

        /// <summary>In GripDrift: how far the view turns from the nose to the movement, from 0 to 1.</summary>
        public float LookAtTravel;

        /// <summary>The speed from which the view does so fully.</summary>
        public float LookAtTravelSpeed;

        /// <summary>Explains the first value that would break the view for good, or returns null.</summary>
        public string FindProblem()
        {
            if (!(LoopTurnSpeed > 0f && float.IsFinite(LoopTurnSpeed)))
                return "The Camera's LoopTurnSpeed must be above 0.";
            if (!(LookAtTravelSpeed > 0f && float.IsFinite(LookAtTravelSpeed)))
                return "The Camera's LookAtTravelSpeed must be above 0.";
            if (!(LookAtTravel >= 0f && LookAtTravel <= 1f))
                return "The Camera's LookAtTravel must be from 0 to 1.";
            if (!(LevelingResponse > 0f && float.IsFinite(LevelingResponse)))
                return "The Camera's LevelingResponse must be above 0, or the horizon would stay tilted.";
            return null;
        }
    }

    /// <summary>Presentation only: a trail and a wider view for a short time after a Dash.</summary>
    [Serializable]
    public sealed class DashEffectTuning
    {
        public float Seconds;
        public float TrailWidth;

        /// <summary>In degrees, added to the camera's own.</summary>
        public float FieldOfView;
        public float Response;
    }

    /// <summary>Presentation only: the signs of a supersonic Ship, which stay for as long as it is.</summary>
    [Serializable]
    public sealed class SupersonicEffectTuning
    {
        public float TrailSeconds;
        public float TrailWidth;

        /// <summary>In degrees, added to the camera's own. The one of a Dash comes first.</summary>
        public float FieldOfView;

        /// <summary>Explains the first value that would break the effect, or returns null.</summary>
        public string FindProblem()
        {
            if (!(TrailSeconds >= 0f && TrailWidth >= 0f && float.IsFinite(TrailSeconds) && float.IsFinite(TrailWidth)))
                return "SupersonicEffect's TrailSeconds and TrailWidth must be at least 0.";
            if (!(FieldOfView >= 0f && float.IsFinite(FieldOfView)))
                return "SupersonicEffect's FieldOfView must be at least 0.";
            return null;
        }
    }

    /// <summary>Presentation only: how long the flames of the Engines are, in metres.</summary>
    [Serializable]
    public sealed class FlameTuning
    {
        public float IdleLength;
        public float ThrustLength;
        public float DashLength;
        public float Response;
    }

    /// <summary>
    /// Presentation only: the text on the screen. Heights are a share of the screen's height, so they look
    /// the same on any screen.
    /// </summary>
    [Serializable]
    public sealed class DisplayTuning
    {
        public float TextHeight;

        /// <summary>For the list of controls, which appears at the start and with each new flight model.</summary>
        public float ControlsTextHeight;
        public float ControlsSeconds;

        /// <summary>The marker shows where the Ship is going, this many metres ahead.</summary>
        public float MarkerDistance;
        public float MarkerHeight;

        /// <summary>Slower than this, the marker is hidden.</summary>
        public float MarkerLeastSpeed;

        /// <summary>
        /// In metres. A hidden Cargo gets its name on the screen when the player sees it from this near. Never
        /// through walls: it still has to be found.
        /// </summary>
        public float CargoSightDistance;

        /// <summary>How long the screen says who took or lost the Cargo.</summary>
        public float NewsSeconds;
    }

    /// <summary>Presentation only: how devices become a ShipInput.</summary>
    [Serializable]
    public sealed class ControlsTuning
    {
        public float MouseDegreesPerPixel;
        public float MouseCarrySeconds;
        public bool InvertPitch;

        /// <summary>
        /// Pulled this far, from 0 to 1, the right trigger counts as fully pulled. Without it, a finger that
        /// stops just before the end slowly loses the speed of a Dash.
        /// </summary>
        public float RightTriggerFullFrom;

        /// <summary>
        /// Pulled less than this, the left trigger counts as released, because a finger often rests on it.
        /// Beyond, it is read as it is, so a drift and a brake begin where their own values say.
        /// </summary>
        public float LeftTriggerFrom;

        /// <summary>Explains the first value that would break the controls, or returns null.</summary>
        public string FindProblem()
        {
            if (!(RightTriggerFullFrom > 0f && RightTriggerFullFrom <= 1f))
                return "The Controls' RightTriggerFullFrom must be above 0 and at most 1.";
            if (!(LeftTriggerFrom >= 0f && LeftTriggerFrom < 1f))
                return "The Controls' LeftTriggerFrom must be from 0 to below 1.";
            return null;
        }
    }
}
