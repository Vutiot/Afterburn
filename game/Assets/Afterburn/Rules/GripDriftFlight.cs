using System;
using System.Numerics;

namespace Afterburn.Rules
{
    /// <summary>
    /// Experimental, to compare with HoverFlight. Inspired by Wipeout and the drift of Squadrons: the Ship
    /// moves where its nose points, unless it drifts. It leaves part of the hover rule FR-1 on purpose:
    /// there is no thrust sideways or up, and it coasts for a long time. The Engines still carry its whole
    /// weight at any speed, so a slow Ship hangs in the air and can aim before it leaves, and never sinks.
    /// </summary>
    public sealed class GripDriftFlight : IFlightModel
    {
        public FlightModelTuning Tuning(GameTuningData tuning) => tuning.GripDrift;

        /// <summary>
        /// Grip would turn a fall into forward speed almost at once. So the faster the fall, the longer the
        /// Ship slides before it grips.
        /// </summary>
        public FlightMemory Start(Vector3 velocity, GameTuningData tuning) => new FlightMemory
        {
            SlideSeconds = tuning.GripDrift.GripReturnSeconds
                + MathF.Max(0f, -velocity.Y) / tuning.GripDrift.FallRecovery,
        };

        /// <summary>
        /// To the side, forward or back, where the left stick or its keys point, as seen from the Ship. The
        /// triggers only push, brake and drift, so they give no direction.
        /// </summary>
        public ShipInput DashSteering(in ShipInput input) => input.StickSteering();

        public Vector2 TurnSpeed(float speed, GameTuningData tuning) =>
            new Vector2(tuning.GripDrift.YawSpeed, tuning.GripDrift.PitchSpeed) * TurnShare(speed, tuning.GripDrift);

        public Vector3 LinearAcceleration(
            in ShipInput input, in ShipMotion ship, ref FlightMemory memory, GameTuningData gameTuning, float tickSeconds)
        {
            var tuning = gameTuning.GripDrift;
            var trigger = LeftTrigger(input, tuning);
            var drifting = trigger > tuning.DriftTrigger;
            var thrust = MathF.Max(input.RightTrigger, MathF.Max(input.Keys.Z, input.Keys.Y))
                * (drifting ? tuning.DriftThrust : 1f);
            memory.Thrust = thrust;
            memory.Drifting = drifting;

            // A Dash slides as well, or grip would turn it towards the nose before it is felt.
            if (drifting || ship.Dashed)
                memory.SlideSeconds = MathF.Max(memory.SlideSeconds, tuning.GripReturnSeconds);
            var grip = 1f - MathF.Min(1f, memory.SlideSeconds / tuning.GripReturnSeconds);
            memory.SlideSeconds = MathF.Max(0f, memory.SlideSeconds - tickSeconds);

            var nose = Vector3.Transform(Vector3.UnitZ, ship.Rotation);
            var turnGrip = TurnGrip(ship, gameTuning);
            var perSecond = Between(1f / tuning.DriftGripSeconds, turnGrip / tuning.GripSeconds, grip);
            var next = Vector3.Lerp(
                ship.Velocity, nose * ship.Velocity.Length(), MathF.Min(1f, perSecond * tickSeconds));
            next *= MathF.Exp(-tickSeconds / CoastSeconds(trigger, tuning));
            next = FlightMath.Push(next, nose * (thrust * tuning.Thrust * tickSeconds), tuning.MaxSpeed);
            next = FlightMath.SlowTo(next, tuning.MaxSpeed, tuning.OverspeedFade * tickSeconds);
            // Pushing keeps the speed of a Dash, as far as the nose points along the movement. In a drift the
            // Ship slides on without its grip, which is the same as letting go, and the brake works against it.
            var push = drifting ? -BrakePull(trigger, tuning) : FlightMath.Along(nose * thrust, ship.Velocity);
            next += KeptSpeed.Correction(
                ship.Velocity, next, push,
                tuning.DashKept, ship.DashSpeedLeft, tuning.MaxSpeed, gameTuning.KeptSpeed, tickSeconds, turnGrip);
            return (next - ship.Velocity) / tickSeconds;
        }

        public Vector3 AngularAcceleration(
            in ShipInput input, in ShipMotion ship, GameTuningData gameTuning, float tickSeconds)
        {
            var tuning = gameTuning.GripDrift;
            var turnSpeed = TurnSpeed(ship.Velocity.Length(), gameTuning);
            if (LeftTrigger(input, tuning) > tuning.DriftTrigger)
                turnSpeed.X *= tuning.DriftTurn;
            // Both sticks steer, and so do the keys of the left one, as in a race.
            var yaw = Math.Clamp(input.Yaw + input.Stick.X + input.Keys.X, -1f, 1f);
            var wanted = FlightMath.LevelTurn(
                yaw, input.Pitch, ship.Rotation,
                turnSpeed.X, turnSpeed.Y, tuning.MaxPitch, tuning.LevelingResponse);
            return (wanted - ship.AngularVelocity)
                * (FlightMath.ShareClosed(tickSeconds, tuning.TurnSeconds) / tickSeconds);
        }

        /// <summary>
        /// Drifts with a light pull and brakes as well with a strong one. The key for down is the light
        /// pull and the key for back the full one, because a key cannot be pressed halfway.
        /// </summary>
        private static float LeftTrigger(in ShipInput input, GripDriftTuning tuning)
        {
            var lightPull = (tuning.DriftTrigger + tuning.BrakeTrigger) / 2f;
            return MathF.Max(input.LeftTrigger, MathF.Max(-input.Keys.Z, -input.Keys.Y * lightPull));
        }

        /// <summary>
        /// How many times stronger the grip is for how fast the nose turns now. What a turn costs grows with the
        /// square of that, and so does this. It is at least 1, so a slow turn or none, as in a Dash to the side,
        /// is the same with any TurnGrip.
        /// </summary>
        private float TurnGrip(in ShipMotion ship, GameTuningData tuning)
        {
            var fullTurn = TurnSpeed(ship.Velocity.Length(), tuning).X * FlightMath.DegreesToRadians;
            var share = MathF.Min(1f, ship.AngularVelocity.Length() / fullTurn);
            return MathF.Max(1f, tuning.GripDrift.TurnGrip * share * share);
        }

        private static float CoastSeconds(float trigger, GripDriftTuning tuning) => trigger < tuning.BrakeTrigger
            ? tuning.CoastSeconds
            : Between(tuning.LightBrakeSeconds, tuning.FullBrakeSeconds, BrakePull(trigger, tuning));

        /// <summary>How far the trigger is pulled beyond the point where it brakes, from 0 to 1.</summary>
        private static float BrakePull(float trigger, GripDriftTuning tuning) =>
            MathF.Max(0f, trigger - tuning.BrakeTrigger) / (1f - tuning.BrakeTrigger);

        /// <summary>
        /// Turning is best at a middle speed, so slowing down for a corner pays off. Beyond MaxSpeed, with the
        /// speed of a Dash, it gets worse and worse: a tight place then takes the brake or a drift.
        /// </summary>
        private static float TurnShare(float speed, GripDriftTuning tuning)
        {
            if (speed < tuning.BestTurnSpeed)
                return Between(tuning.TurnAtRest, 1f, speed / tuning.BestTurnSpeed);
            if (speed > tuning.MaxSpeed)
                return tuning.TurnAtMaxSpeed * MathF.Pow(tuning.MaxSpeed / speed, tuning.TurnFalloff);
            return Between(1f, tuning.TurnAtMaxSpeed,
                (speed - tuning.BestTurnSpeed) / (tuning.MaxSpeed - tuning.BestTurnSpeed));
        }

        private static float Between(float from, float to, float share) => from + (to - from) * share;
    }

    [Serializable]
    public sealed class GripDriftTuning : FlightModelTuning
    {
        public float Thrust;

        /// <summary>The share of the thrust that is left in a drift.</summary>
        public float DriftThrust;

        /// <summary>
        /// How fast speed above MaxSpeed fades when none is kept, on top of coasting, per second squared.
        /// </summary>
        public float OverspeedFade;

        /// <summary>
        /// How much of the speed of a Dash the player keeps by pushing. At 1 it stays, at 0 it fades by itself,
        /// and at 0.5 it fades half as fast.
        /// </summary>
        public float DashKept;

        /// <summary>About two thirds of the way back to the nose are done after this time.</summary>
        public float GripSeconds;
        public float DriftGripSeconds;

        /// <summary>
        /// How many times stronger the grip is in a full turn, which then costs as many times less of a Dash.
        /// With 4 times as much, a Ship can turn twice as fast and loses no more speed.
        /// </summary>
        public float TurnGrip;

        /// <summary>From the end of a drift or a Dash to the full grip.</summary>
        public float GripReturnSeconds;

        /// <summary>
        /// How fast relit Engines get a hold of a fall, per second squared: a fall twice as fast slides
        /// twice as long.
        /// </summary>
        public float FallRecovery;

        /// <summary>About two thirds of the speed are gone after this time without thrust.</summary>
        public float CoastSeconds;

        /// <summary>How far the left trigger is pulled to drift, from 0 to 1.</summary>
        public float DriftTrigger;

        /// <summary>How far it is pulled to brake as well.</summary>
        public float BrakeTrigger;

        /// <summary>Like CoastSeconds, where the brake begins and with the trigger fully pulled.</summary>
        public float LightBrakeSeconds;
        public float FullBrakeSeconds;

        /// <summary>At the speed where the Ship turns best.</summary>
        public float YawSpeed;
        public float PitchSpeed;
        public float BestTurnSpeed;

        /// <summary>The share of YawSpeed and PitchSpeed that is left at rest and at MaxSpeed.</summary>
        public float TurnAtRest;
        public float TurnAtMaxSpeed;

        /// <summary>
        /// How quickly turning gets worse beyond MaxSpeed. At 0 it does not. At 1 a Ship twice as fast turns
        /// half as fast, so its turns are four times as wide.
        /// </summary>
        public float TurnFalloff;

        /// <summary>Multiplies the yaw in a drift.</summary>
        public float DriftTurn;
        public float MaxPitch;

        /// <summary>About two thirds of a change of turning are done after this time.</summary>
        public float TurnSeconds;
        public float LevelingResponse;

        /// <summary>Presentation only: how far the visible Ship leans in the sharpest turn, in degrees.</summary>
        public float BankAngle;

        public override string FindProblem(float ticksPerSecond = float.PositiveInfinity)
        {
            if (!AllAboveZero(MaxSpeed, Thrust, OverspeedFade, FallRecovery))
                return "MaxSpeed, Thrust, OverspeedFade and FallRecovery must be above 0.";
            if (!(DriftThrust >= 0f && DriftThrust <= 1f))
                return "DriftThrust must be from 0 to 1.";
            if (!AllAboveZero(GripSeconds, DriftGripSeconds, GripReturnSeconds))
                return "GripSeconds, DriftGripSeconds and GripReturnSeconds must be above 0.";
            if (!(TurnGrip >= 1f && float.IsFinite(TurnGrip)))
                return "TurnGrip must be at least 1.";
            if (!AllAboveZero(CoastSeconds, LightBrakeSeconds, FullBrakeSeconds))
                return "CoastSeconds, LightBrakeSeconds and FullBrakeSeconds must be above 0.";
            if (!(DriftTrigger > 0f && BrakeTrigger > DriftTrigger && BrakeTrigger < 1f))
                return "DriftTrigger must be above 0, and BrakeTrigger between DriftTrigger and 1.";
            if (!(BestTurnSpeed > 0f && BestTurnSpeed < MaxSpeed))
                return "BestTurnSpeed must be between 0 and MaxSpeed.";
            if (!AllAboveZero(TurnAtRest, TurnAtMaxSpeed, DriftTurn))
                return "TurnAtRest, TurnAtMaxSpeed and DriftTurn must be above 0.";
            if (!(TurnFalloff >= 0f && TurnFalloff <= 2f))
                return "TurnFalloff must be from 0 to 2, or a fast Ship could not turn any more.";
            if (!float.IsFinite(BankAngle))
                return "BankAngle must be a normal number.";
            return FindDashKeptProblem(DashKept)
                ?? FindTurnProblem(YawSpeed, PitchSpeed, MaxPitch, TurnSeconds, LevelingResponse, ticksPerSecond);
        }
    }
}
