using System;
using System.Collections.Generic;
using System.Linq;
using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Sim
{
    /// <summary>
    /// The whole game state and the only thing that changes it. Callers choose how fast to call
    /// Step, so the same code runs in real time, accelerated, or in a test.
    /// </summary>
    public sealed class MatchSimulation
    {
        private readonly PhysicsScene physics;
        private readonly GameTuningData originals;
        private readonly GameTuningData tuning = new GameTuningData();
        private readonly ShipBody[] ships;
        private readonly Vector3[] before;
        private readonly MatchState match;

        // Only for a match with a plan.
        private readonly Impacts impacts;
        private readonly Pose[] starts;
        private readonly System.Numerics.Vector3[] places;
        private readonly bool[] drops;
        private readonly int[] returns;
        private int changesSeen;

        /// <param name="ships">One per player; a player's ID is the index.</param>
        /// <param name="model">How every Ship flies at first.</param>
        /// <param name="plan">
        /// For a match over the Cargo, where impacts destroy Ships. They come back where they are now. Without a plan
        /// it is a free flight, and nothing can happen to them.
        /// </param>
        public MatchSimulation(
            PhysicsScene physics, GameTuningData tuning, IReadOnlyList<ShipBody> ships, FlightModel model,
            MatchPlan plan = null, bool speedLimitOn = true)
        {
            if (!physics.IsValid())
                throw new ArgumentException("The physics scene is not valid.", nameof(physics));
            if (physics == Physics.defaultPhysicsScene && Physics.simulationMode != SimulationMode.Script)
                throw new InvalidOperationException("Physics must use SimulationMode.Script, or Unity would also step it.");
            var problem = tuning.FindProblem();
            if (problem != null)
                throw new ArgumentException(problem, nameof(tuning));
            if (plan != null && plan.Teams.Count != ships.Count)
                throw new ArgumentException("The plan needs one team per Ship.", nameof(plan));

            this.physics = physics;
            originals = tuning;
            this.ships = new ShipBody[ships.Count];
            for (var player = 0; player < ships.Count; player++)
                this.ships[player] = ships[player];
            before = new Vector3[ships.Count];
            match = new MatchState(ships.Count, this.tuning, model, plan, speedLimitOn);
            Tune();
            TickSeconds = 1f / tuning.TicksPerSecond;
            if (plan != null)
            {
                impacts = new Impacts(physics, this.ships, this.tuning.Hull);
                starts = ships.Select(ship => new Pose(ship.Position, ship.Rotation)).ToArray();
                places = new System.Numerics.Vector3[ships.Count];
                drops = new bool[ships.Count];
                returns = new int[ships.Count];
            }
            StartToFly();
        }

        public long Tick { get; private set; }
        public float TickSeconds { get; }
        public IReadOnlyList<ShipBody> Ships => ships;

        /// <summary>
        /// The values of this moment: the originals, with what the players adjusted for the flight model in use. It
        /// stays the same object, and only Step changes it.
        /// </summary>
        public GameTuningData Tuning => tuning;

        /// <summary>The values this game was given. No player changes them.</summary>
        public GameTuningData Originals => originals;

        /// <summary>What the players adjusted. They change it with their input.</summary>
        public FlightSettings Settings => match.Settings;

        /// <summary>Those of them that the originals do not allow now, so the flight model in use flies without.</summary>
        public FlightSettings LeftOut { get; private set; } = FlightSettings.None;

        /// <summary>How every Ship flies now. Players change it with their input.</summary>
        public FlightModel Model => match.Model;

        /// <summary>Whether a speed limit applies now. Players switch it with their input.</summary>
        public bool SpeedLimitOn => match.SpeedLimitOn && tuning.SpeedLimit > 0f;

        /// <summary>The Cargo, the score and the Hulls. Null in a free flight.</summary>
        public IRounds Rounds => match.Rounds;

        /// <summary>0 when the Dash of this player is ready.</summary>
        public float DashSecondsLeft(int player) => match.DashTicksLeft(player) * TickSeconds;

        /// <summary>0 when the Force Field of this player is ready, or without opponents.</summary>
        public float ForceFieldSecondsLeft(int player) => (match.Powers?.ForceFieldTicksLeft(player) ?? 0) * TickSeconds;

        /// <summary>0 when the hook of this player is ready, or without opponents.</summary>
        public float GrappleSecondsLeft(int player) => (match.Powers?.GrappleTicksLeft(player) ?? 0) * TickSeconds;

        /// <summary>The opponent on the hook of this player, or null.</summary>
        public int? Held(int player) => match.Powers?.Held(player);

        /// <summary>Whether the Ship of this player turns once around itself now.</summary>
        public bool IsFlipping(int player) => match.IsFlipping(player);

        /// <summary>For the player to see. Nothing in the game depends on it.</summary>
        public bool IsSupersonic(int player) => match.IsSupersonic(player);

        /// <summary>Advances the game by one tick, with one input per player.</summary>
        public void Step(IReadOnlyList<ShipInput> inputs)
        {
            if (inputs.Count != ships.Length)
                throw new ArgumentException($"Expected {ships.Length} inputs, got {inputs.Count}.", nameof(inputs));

            Switch(inputs);
            for (var player = 0; player < ships.Length; player++)
            {
                if (!IsDestroyed(player))
                    ApplyFlight(player, inputs[player]);
            }
            if (match.Powers != null)
                ApplyPowers(inputs);

            for (var player = 0; player < ships.Length; player++)
                before[player] = ships[player].Position;
            if (impacts != null)
                impacts.Simulate(ships, TickSeconds);
            else
                physics.Simulate(TickSeconds);
            for (var player = 0; player < ships.Length; player++)
            {
                ships[player].UndoStepThroughWall(physics, before[player]);
                match.UpdateSpeed(player, ships[player].Velocity.magnitude);
            }
            if (match.Rounds != null)
                PlayRound(inputs);
            match.EndTick();
            Tick++;
        }

        private bool IsDestroyed(int player) => match.Rounds != null && match.Rounds.IsDestroyed(player);

        /// <summary>
        /// All of them start from where the Ships are before physics, so the order of the players does not matter.
        /// Walls stop them.
        /// </summary>
        private void ApplyPowers(IReadOnlyList<ShipInput> inputs)
        {
            var powers = match.Powers;
            for (var player = 0; player < ships.Length; player++)
                places[player] = ships[player].Position.ToNumerics();
            for (var player = 0; player < ships.Length; player++)
            {
                if (IsDestroyed(player))
                    continue;
                if (inputs[player].ForceField && powers.TryForceField(player))
                {
                    for (var other = 0; other < ships.Length; other++)
                    {
                        if (!powers.AreOpponents(player, other) || !CanReach(player, other))
                            continue;
                        var push = powers.Push(places[player], places[other]).ToUnity();
                        if (push == Vector3.zero)
                            continue;
                        PushWithinLimit(other, push);
                        powers.Loosen(other);
                    }
                }
                if (inputs[player].Grapple)
                {
                    var from = player;
                    // During a flip the view stays, so the player aims as if the Ship was at home already.
                    var aim = match.IsFlipping(player) ? match.FlipHome(player) : ships[player].Rotation.ToNumerics();
                    var nose = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitZ, aim);
                    powers.TryGrapple(player, nose, places, other => CanReach(from, other));
                }
            }
            for (var player = 0; player < ships.Length; player++)
            {
                if (powers.Held(player) is not int held)
                    continue;
                var approach = (ships[held].Velocity - ships[player].Velocity).ToNumerics();
                PushWithinLimit(held, powers.Pull(player, places, approach, CanReach(player, held)).ToUnity());
            }

            bool CanReach(int player, int other) => !IsDestroyed(player) && !IsDestroyed(other)
                && ships[player].HasWay(physics, ships[player].Position, ships[other].Position);

            // The flight itself has already kept to the limit in this tick.
            void PushWithinLimit(int player, Vector3 push)
            {
                if (SpeedLimitOn)
                    push += SpeedLimit.Correction(
                        ships[player].SpeedOfNextStep(TickSeconds).ToNumerics(), push.ToNumerics(), tuning.SpeedLimit, 0f)
                        .ToUnity();
                ships[player].Push(push);
            }
        }

        /// <summary>Everything that happens after physics: damage, the Cargo and returns, in this order (AD-3).</summary>
        private void PlayRound(IReadOnlyList<ShipInput> inputs)
        {
            var rounds = match.Rounds;
            for (var player = 0; player < ships.Length; player++)
            {
                var flew = !rounds.IsDestroyed(player);
                rounds.Strike(player, impacts.Damage(player));
                if (flew && rounds.IsDestroyed(player))
                    ships[player].Destroy();
                places[player] = ships[player].Position.ToNumerics();
                drops[player] = inputs[player].DropCargo;
            }
            rounds.EndTick(places, drops);

            for (var player = 0; player < ships.Length; player++)
            {
                if (rounds.Returns(player) == returns[player])
                    continue;
                ships[player].Place(FreeStart(player));
                returns[player] = rounds.Returns(player);
                match.Restart(player);
                ships[player].Memory = Start(FlightModels.Of(match.Model), ships[player], tuning);
            }
        }

        /// <summary>The start of this player, or right next to it while somebody else is there.</summary>
        private Pose FreeStart(int player)
        {
            var start = starts[player];
            var spacing = tuning.Network.StartSpacing;
            for (var step = 0; step <= 2 * ships.Length; step++)
            {
                // 0, 1, -1, 2, -2 and so on.
                var side = (step + 1) / 2 * (step % 2 == 0 ? -1 : 1);
                var place = start.position + start.rotation * Vector3.right * (side * spacing);
                if (IsFree(place) && ships[player].HasWay(physics, start.position, place))
                    return new Pose(place, start.rotation);
            }
            return start;

            bool IsFree(Vector3 place)
            {
                for (var other = 0; other < ships.Length; other++)
                {
                    // Not those who are about to begin again as well, because they will not stay there.
                    if (other != player && match.Rounds.Returns(other) == returns[other]
                        && !match.Rounds.IsDestroyed(other)
                        && Vector3.Distance(ships[other].Position, place) < spacing * 0.99f)
                        return false;
                }
                return true;
            }
        }

        private static FlightMemory Start(IFlightModel flight, ShipBody ship, GameTuningData tuning) =>
            flight.Start(ship.Velocity.ToNumerics(), tuning);

        /// <summary>Applies what the players ask for all of them, before anything flies.</summary>
        private void Switch(IReadOnlyList<ShipInput> inputs)
        {
            var (model, settings, cruise) = (match.Model, match.Settings, CruiseSpeed);
            foreach (var input in inputs)
                match.Switch(input);
            if (match.Model != model || match.Settings != settings || originals.Changes != changesSeen)
            {
                Tune();
                if (CruiseSpeed < cruise)
                    match.LowerMaxSpeed(cruise, CruiseSpeed);
            }
            if (match.Model != model)
                StartToFly();
        }

        private float CruiseSpeed => FlightModels.Of(match.Model).Tuning(tuning).MaxSpeed;

        /// <summary>
        /// Starts from the originals each time, so nothing adds up, and each flight model gets its own values.
        /// </summary>
        private void Tune()
        {
            changesSeen = originals.Changes;
            LeftOut = FlightSettings.None;
            if (FindProblemWith(match.Settings) == null)
                return;
            // The sliders allow for the originals of today, but those can change. One after the other shows which
            // setting does not fit any more.
            var (model, fitting) = (match.Model, FlightSettings.None);
            foreach (var setting in FlightSliders.All)
            {
                var value = match.Settings.Of(model, setting);
                var problem = FindProblemWith(fitting.With(model, setting, value));
                if (problem == null)
                {
                    fitting = fitting.With(model, setting, value);
                    continue;
                }
                LeftOut = LeftOut.With(model, setting, value);
                Debug.LogWarning($"The game leaves out the {setting} for {model}. {problem}");
            }
            FindProblemWith(fitting);
        }

        /// <summary>Tunes the game with these settings, and tells what is wrong with that, or returns null.</summary>
        private string FindProblemWith(FlightSettings settings)
        {
            GameTuning.Copy(originals, tuning);
            settings.ApplyTo(tuning, match.Model);
            return tuning.FindProblem();
        }

        private void StartToFly()
        {
            foreach (var ship in ships)
                ship.Memory = Start(FlightModels.Of(match.Model), ship, tuning);
        }

        private void ApplyFlight(int player, in ShipInput input)
        {
            var ship = ships[player];
            var flight = FlightModels.Of(match.Model);
            ship.ResistSpin(tuning.Flight.SpinResistance);

            // A Dash always leaves the Engines on, so it wins over a toggle in the same tick.
            var dashes = input.Dash && match.TryDash(player);
            var enginesOn = dashes || ship.EnginesOn != input.ToggleEngines;
            if (enginesOn && !ship.EnginesOn)
                ship.Memory = Start(flight, ship, tuning);
            ship.SwitchEngines(enginesOn);

            var velocity = ship.Velocity.ToNumerics();
            var rotation = ship.Rotation.ToNumerics();
            match.UpdateSteering(player, input, Vector3.Dot(ship.AngularVelocity, ship.Rotation * Vector3.forward));
            // Only the Engines can start a flip, but it ends without them too.
            if (input.Flip && enginesOn)
                match.TryFlip(player, flight.DashSteering(input), rotation);
            var push = System.Numerics.Vector3.Zero;
            if (dashes)
            {
                // During a flip the view stays, so the player sees the Ship as if it was at home already.
                push = Dash.Push(
                    flight.DashSteering(input), match.IsFlipping(player) ? match.FlipHome(player) : rotation, tuning.Dash);
                match.AddDashSpeed(player, (velocity + push).Length(), flight.Tuning(tuning).MaxSpeed);
            }
            // Physics adds the push later in this tick, but thrust must already take it into account.
            var motion = new ShipMotion(
                rotation, velocity + push, ship.AngularVelocity.ToNumerics(), dashes, match.DashSpeedLeft(player),
                match.FlipRotation(player, rotation), match.SteadyTicks(player) * TickSeconds,
                match.FlipSeconds(player));

            var acceleration = new System.Numerics.Vector3(0f, -tuning.Flight.Gravity, 0f);
            if (enginesOn)
            {
                var memory = ship.Memory;
                acceleration = flight.LinearAcceleration(input, motion, ref memory, tuning, TickSeconds);
                ship.Memory = memory;
                acceleration *= match.Powers?.EngineShare(player) ?? 1f;
            }

            if (dashes)
                ship.Push(push.ToUnity());
            ship.Accelerate(acceleration.ToUnity());
            ship.AccelerateTurn(flight.AngularAcceleration(input, motion, tuning, TickSeconds).ToUnity());
            if (SpeedLimitOn)
            {
                // A Ship already above the limit slows down as fast as a fall would speed it up, but a player who
                // wants to fall slowly does not want a weaker limit.
                ship.Push(SpeedLimit.Correction(
                    velocity, push + acceleration * TickSeconds, tuning.SpeedLimit,
                    Mathf.Max(tuning.Flight.Gravity, originals.Flight.Gravity) * TickSeconds).ToUnity());
            }
        }
    }
}
