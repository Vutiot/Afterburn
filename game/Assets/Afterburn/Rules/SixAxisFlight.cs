using System;
using System.Numerics;

namespace Afterburn.Rules
{
    /// <summary>
    /// Experimental, to compare with HoverFlight. Inspired by Descent and Overload: thrust on every axis
    /// adds up, and the same drag on every axis lets the Ship glide and drift. This is also the inertia
    /// Al asked for. Without input the Ship still stops and hovers, as FR-1 asks.
    /// </summary>
    public sealed class SixAxisFlight : IFlightModel
    {
        public FlightModelTuning Tuning(GameTuningData tuning) => tuning.SixAxis;

        /// <summary>Drag alone gives a fall the distance it needs, so there is nothing to remember.</summary>
        public FlightMemory Start(Vector3 velocity, GameTuningData tuning) => default;

        /// <summary>The same as HoverFlight: the Dash goes where thrust would go.</summary>
        public ShipInput DashSteering(in ShipInput input) => input;

        public Vector2 TurnSpeed(float speed, GameTuningData tuning) =>
            new Vector2(tuning.SixAxis.YawSpeed, tuning.SixAxis.PitchSpeed);

        public Vector3 LinearAcceleration(
            in ShipInput input, in ShipMotion ship, ref FlightMemory memory, GameTuningData gameTuning, float tickSeconds)
        {
            var tuning = gameTuning.SixAxis;
            var axes = Axes(input);
            memory.Thrust = MathF.Min(1f, axes.Length());

            // Like HoverFlight: sideways and forward follow the Ship, vertical follows the world.
            var thrust = Vector3.Transform(
                    new Vector3(axes.X * tuning.SideThrust, 0f, axes.Z * tuning.ForwardThrust), ship.Rotation)
                + Vector3.UnitY * (axes.Y * tuning.SideThrust);
            var next = FlightMath.Push(ship.Velocity, thrust * tickSeconds, tuning.MaxSpeed)
                * MathF.Exp(-tickSeconds / tuning.GlideSeconds);
            return (next - ship.Velocity) / tickSeconds;
        }

        public Vector3 AngularAcceleration(
            in ShipInput input, in ShipMotion ship, GameTuningData gameTuning, float tickSeconds)
        {
            var tuning = gameTuning.SixAxis;
            var wanted = FlightMath.LevelTurn(
                input.Yaw, input.Pitch, ship.Rotation,
                tuning.YawSpeed, tuning.PitchSpeed, tuning.MaxPitch, tuning.LevelingResponse);
            return (wanted - ship.AngularVelocity)
                * (FlightMath.ShareClosed(tickSeconds, tuning.TurnSeconds) / tickSeconds);
        }

        /// <summary>The same controls as HoverFlight, but every axis can be at full strength together.</summary>
        private static Vector3 Axes(in ShipInput input)
        {
            var keys = input.Keys;
            var stick = Squared(input.Stick);
            var sideways = stick.LengthSquared() > keys.X * keys.X + keys.Z * keys.Z ? stick : new Vector2(keys.X, keys.Z);
            var up = MathF.Max(input.RightTrigger, keys.Y) - MathF.Max(input.LeftTrigger, -keys.Y);
            return new Vector3(sideways.X, up, sideways.Y);
        }

        /// <summary>Stretches the round stick to a square, so a diagonal reaches full strength on both axes.</summary>
        private static Vector2 Squared(Vector2 stick)
        {
            var longest = MathF.Max(MathF.Abs(stick.X), MathF.Abs(stick.Y));
            if (longest == 0f)
                return stick;
            return Vector2.Clamp(stick * (stick.Length() / longest), -Vector2.One, Vector2.One);
        }
    }

    [Serializable]
    public sealed class SixAxisTuning : FlightModelTuning
    {
        public float ForwardThrust;

        /// <summary>Sideways, up and down.</summary>
        public float SideThrust;

        /// <summary>How long the Ship glides: about two thirds of its speed are gone after this time.</summary>
        public float GlideSeconds;
        public float YawSpeed;
        public float PitchSpeed;
        public float MaxPitch;

        /// <summary>About two thirds of a change of turning are done after this time.</summary>
        public float TurnSeconds;
        public float LevelingResponse;

        /// <summary>The speed that side thrust reaches against the drag.</summary>
        public float SideSpeed => SideThrust * GlideSeconds;

        public override string FindProblem(float ticksPerSecond = float.PositiveInfinity)
        {
            if (!AllAboveZero(MaxSpeed, ForwardThrust, SideThrust, GlideSeconds))
                return "MaxSpeed, ForwardThrust, SideThrust and GlideSeconds must be above 0.";
            return FindCommonProblem()
                ?? FindTurnProblem(YawSpeed, PitchSpeed, MaxPitch, TurnSeconds, LevelingResponse, ticksPerSecond);
        }
    }
}
