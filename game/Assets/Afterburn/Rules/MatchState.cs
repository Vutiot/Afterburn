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

        /// <param name="model">How every Ship flies at first.</param>
        public MatchState(int players, GameTuningData tuning, FlightModel model)
        {
            Model = model;
            this.tuning = tuning;
            dashTicksLeft = new int[players];
        }

        public FlightModel Model { get; private set; }

        /// <summary>Whether the tuned speed limit applies. It stays as it is when the flight model changes.</summary>
        public bool SpeedLimitOn { get; private set; } = true;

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

        /// <summary>Call once at the end of every tick.</summary>
        public void EndTick()
        {
            for (var player = 0; player < dashTicksLeft.Length; player++)
                dashTicksLeft[player] = Math.Max(0, dashTicksLeft[player] - 1);
        }
    }
}
