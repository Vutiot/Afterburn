using System;

namespace Afterburn.Rules
{
    /// <summary>
    /// What the rules remember from one tick to the next. Physics keeps the rest: position, speed
    /// and Engines. The flight model and the speed limit are the same for every player.
    /// </summary>
    public sealed class MatchState
    {
        private readonly GameTuningData tuning;
        private readonly int[] dashTicksLeft;
        private readonly int[] supersonicTicksLeft;
        private readonly float[] dashSpeedLeft;

        // The lowest MaxSpeed since the Dashes that dashSpeedLeft comes from.
        private readonly float[] dashedFrom;

        /// <param name="model">How every Ship flies at first.</param>
        public MatchState(int players, GameTuningData tuning, FlightModel model)
        {
            Model = model;
            this.tuning = tuning;
            dashTicksLeft = new int[players];
            supersonicTicksLeft = new int[players];
            dashSpeedLeft = new float[players];
            dashedFrom = new float[players];
        }

        public FlightModel Model { get; private set; }

        /// <summary>Whether the tuned speed limit applies. It stays as it is when the flight model changes.</summary>
        public bool SpeedLimitOn { get; private set; } = true;

        /// <summary>What the players adjusted, for every flight model.</summary>
        public FlightSettings Settings { get; private set; } = FlightSettings.None;

        /// <summary>Does what one player asks for all of them.</summary>
        public void Switch(in ShipInput input)
        {
            var step = (input.NextModel ? 1 : 0) - (input.PreviousModel ? 1 : 0);
            if (input.ChosenModel is FlightModel chosen)
                Model = chosen;
            else if (step != 0)
                Model = FlightModels.Further(Model, step);
            if (input.ToggleSpeedLimit)
                SpeedLimitOn = !SpeedLimitOn;
            if (input.Settings != null)
                Settings = input.Settings;
        }

        /// <summary>0 when the Dash is ready.</summary>
        public int DashTicksLeft(int player) => dashTicksLeft[player];

        /// <summary>Uses the Dash if it is ready. Otherwise nothing changes, not even the cooldown.</summary>
        public bool TryDash(int player)
        {
            if (dashTicksLeft[player] > 0)
                return false;
            dashTicksLeft[player] = (int)MathF.Round(tuning.Dash.Cooldown * tuning.TicksPerSecond);
            return true;
        }

        /// <summary>
        /// How fast its Dashes made the Ship of this player, less what it has lost since: speed that comes back
        /// in a fall is not theirs. 0 before the first one.
        /// </summary>
        public float DashSpeedLeft(int player) => dashSpeedLeft[player];

        /// <summary>Call in the tick of a Dash. What a fall gave the Ship before does not count.</summary>
        /// <param name="speed">With the push of the Dash.</param>
        /// <param name="maxSpeed">Of the flight model.</param>
        public void AddDashSpeed(int player, float speed, float maxSpeed)
        {
            if (IsDashOver(player, maxSpeed))
                dashedFrom[player] = maxSpeed;
            dashSpeedLeft[player] = MathF.Min(speed, MathF.Max(dashSpeedLeft[player], maxSpeed) + tuning.Dash.Speed);
        }

        /// <summary>
        /// Call when the MaxSpeed of the flight model drops. A Dash on top of it drops as well, but only by what is
        /// below the speed where it began, because a rise before gave it nothing.
        /// </summary>
        public void LowerMaxSpeed(float before, float now)
        {
            for (var player = 0; player < dashSpeedLeft.Length; player++)
            {
                // What is left of an old Dash is only flying at the speed of before.
                dashSpeedLeft[player] = IsDashOver(player, before)
                    ? 0f
                    : dashSpeedLeft[player] - MathF.Max(0f, dashedFrom[player] - now);
                dashedFrom[player] = MathF.Min(dashedFrom[player], now);
            }
        }

        private bool IsDashOver(int player, float maxSpeed) => dashSpeedLeft[player] <= maxSpeed + KeptSpeed.Rounding;

        /// <summary>
        /// Whether the Ship of this player is, or was a moment ago, as fast as only a Dash or a long fall makes it.
        /// </summary>
        public bool IsSupersonic(int player) => supersonicTicksLeft[player] > 0;

        /// <summary>Call once in every tick for every player, with the speed that physics gave the Ship.</summary>
        public void UpdateSpeed(int player, float speed)
        {
            dashSpeedLeft[player] = MathF.Min(dashSpeedLeft[player], speed);
            var supersonic = tuning.Supersonic;
            if (speed >= supersonic.From)
                supersonicTicksLeft[player] = Math.Max(1, (int)MathF.Round(supersonic.HoldSeconds * tuning.TicksPerSecond));
            else
                supersonicTicksLeft[player] = speed < supersonic.Until ? 0 : Math.Max(0, supersonicTicksLeft[player] - 1);
        }

        /// <summary>Call once at the end of every tick.</summary>
        public void EndTick()
        {
            for (var player = 0; player < dashTicksLeft.Length; player++)
                dashTicksLeft[player] = Math.Max(0, dashTicksLeft[player] - 1);
        }
    }
}
