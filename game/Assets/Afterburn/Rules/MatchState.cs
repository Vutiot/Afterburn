using System;
using System.Numerics;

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

        private readonly Flip[] flips;
        private readonly int[] flipTicks;
        private readonly int[] flipTicksLeft;
        private readonly int[] flipCooldownTicksLeft;
        private readonly int[] steadyTicks;

        // The side where the left stick or its keys are now, the time since they left the middle, and how far the Ship
        // has rolled meanwhile. A stick that points less than a Dash needs is still in the middle.
        private readonly int[] rollSides;
        private readonly int[] rollTicks;
        private readonly float[] rolled;

        /// <param name="model">How every Ship flies at first.</param>
        /// <param name="plan">Null for a flight without Cargo, Hulls and score.</param>
        public MatchState(int players, GameTuningData tuning, FlightModel model, MatchPlan plan = null, bool speedLimitOn = true)
        {
            SpeedLimitOn = speedLimitOn;
            Rounds = plan == null ? null : new RoundState(plan, tuning);
            Powers = plan == null ? null : new PowerState(plan.Teams, tuning);
            Model = model;
            this.tuning = tuning;
            dashTicksLeft = new int[players];
            supersonicTicksLeft = new int[players];
            dashSpeedLeft = new float[players];
            dashedFrom = new float[players];
            flips = new Flip[players];
            flipTicks = new int[players];
            flipTicksLeft = new int[players];
            flipCooldownTicksLeft = new int[players];
            steadyTicks = new int[players];
            rollSides = new int[players];
            rollTicks = new int[players];
            rolled = new float[players];
        }

        /// <summary>The Cargo, the score and the Hulls. Null without a MatchPlan.</summary>
        public RoundState Rounds { get; }

        /// <summary>The Force Fields and the hooks. Null without a MatchPlan, because there are no opponents.</summary>
        public PowerState Powers { get; }

        public FlightModel Model { get; private set; }

        /// <summary>Whether the tuned speed limit applies. It stays as it is when the flight model changes.</summary>
        public bool SpeedLimitOn { get; private set; }

        /// <summary>What the players adjusted, for every flight model.</summary>
        public FlightSettings Settings { get; private set; } = FlightSettings.None;

        /// <summary>Does what one player asks for all of them.</summary>
        public void Switch(in ShipInput input)
        {
            var before = Model;
            var step = (input.NextModel ? 1 : 0) - (input.PreviousModel ? 1 : 0);
            if (input.ChosenModel is FlightModel chosen)
                Model = chosen;
            else if (step != 0)
                Model = FlightModels.Further(Model, step);
            // No other flight model knows how to end a flip.
            if (Model != before)
                Array.Clear(flipTicksLeft, 0, flipTicksLeft.Length);
            if (input.ToggleSpeedLimit)
                SpeedLimitOn = !SpeedLimitOn;
            if (input.Settings != null)
                Settings = input.Settings;
        }

        /// <summary>Forgets how this player flew, because their Ship begins again somewhere else.</summary>
        public void Restart(int player)
        {
            dashTicksLeft[player] = supersonicTicksLeft[player] = 0;
            dashSpeedLeft[player] = dashedFrom[player] = 0f;
            flipTicksLeft[player] = flipCooldownTicksLeft[player] = 0;
            steadyTicks[player] = rollSides[player] = rollTicks[player] = 0;
            rolled[player] = 0f;
            Powers?.Restart(player);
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
        /// Starts a flip in the flight model that has one. During a flip and its cooldown nothing changes.
        /// </summary>
        /// <param name="steering">Its Move is the direction.</param>
        public bool TryFlip(int player, in ShipInput steering, Quaternion rotation)
        {
            if (Model != FlightModel.Rocket || flipCooldownTicksLeft[player] > 0)
                return false;
            var late = (float)rollTicks[player] / tuning.TicksPerSecond - tuning.Rocket.FlipChoiceSeconds;
            var takenBack = rolled[player] * (1f - Math.Clamp(late / tuning.Rocket.FlipChoiceFade, 0f, 1f));
            flips[player] = new Flip(steering, rotation, tuning.Dash.LeastSteering, takenBack);
            flipTicks[player] = flipTicksLeft[player] = Ticks(tuning.Rocket.FlipSeconds);
            flipCooldownTicksLeft[player] = Ticks(tuning.Rocket.FlipCooldown);
            return true;
        }

        public bool IsFlipping(int player) => flipTicksLeft[player] > 0;

        /// <summary>The rotation where the flip of this player ends. Only while it lasts.</summary>
        public Quaternion FlipHome(int player) => flips[player].Home;

        /// <summary>
        /// Where the flip of this player turns the Ship by the end of this tick. Null without one. The turn is over one
        /// tick early, and in the last one the Ship stops turning, wherever it is.
        /// </summary>
        /// <param name="rotation">Of the Ship now.</param>
        public Quaternion? FlipRotation(int player, Quaternion rotation) => flipTicksLeft[player] switch
        {
            0 => null,
            1 => rotation,
            var left => flips[player].At(1f - (left - 2f) / (flipTicks[player] - 1f)),
        };

        /// <summary>How long the flip of this player takes, from its beginning.</summary>
        public float FlipSeconds(int player) => (float)flipTicks[player] / tuning.TicksPerSecond;

        private int Ticks(float seconds) => (int)MathF.Round(seconds * tuning.TicksPerSecond);

        /// <summary>For how long this player has not asked the Ship to turn.</summary>
        public int SteadyTicks(int player) => steadyTicks[player];

        /// <summary>Call once in every tick for every player, before a flip starts and the Ship flies.</summary>
        /// <param name="rolling">How fast the Ship turns around its nose, in radians per second.</param>
        public void UpdateSteering(int player, in ShipInput input, float rolling)
        {
            var turns = input.Yaw != 0f || input.Pitch != 0f || input.Roll != 0f;
            steadyTicks[player] = turns || IsFlipping(player) ? 0 : steadyTicks[player] + 1;

            var side = MathF.Abs(input.Roll) < tuning.Dash.LeastSteering ? 0 : Math.Sign(input.Roll);
            var goesOn = side == rollSides[player] && side != 0 && !IsFlipping(player);
            rollSides[player] = side;
            rollTicks[player] = goesOn ? rollTicks[player] + 1 : 0;
            rolled[player] = goesOn ? rolled[player] + rolling / tuning.TicksPerSecond : 0f;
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
            Powers?.EndTick();
            for (var player = 0; player < dashTicksLeft.Length; player++)
            {
                dashTicksLeft[player] = Math.Max(0, dashTicksLeft[player] - 1);
                flipTicksLeft[player] = Math.Max(0, flipTicksLeft[player] - 1);
                flipCooldownTicksLeft[player] = Math.Max(0, flipCooldownTicksLeft[player] - 1);
            }
        }
    }
}
