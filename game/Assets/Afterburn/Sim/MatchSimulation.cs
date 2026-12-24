using System;
using System.Collections.Generic;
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
        private int changesSeen;

        /// <param name="ships">One per player; a player's ID is the index.</param>
        /// <param name="model">How every Ship flies at first.</param>
        public MatchSimulation(
            PhysicsScene physics, GameTuningData tuning, IReadOnlyList<ShipBody> ships, FlightModel model)
        {
            if (!physics.IsValid())
                throw new ArgumentException("The physics scene is not valid.", nameof(physics));
            if (physics == Physics.defaultPhysicsScene && Physics.simulationMode != SimulationMode.Script)
                throw new InvalidOperationException("Physics must use SimulationMode.Script, or Unity would also step it.");
            var problem = tuning.FindProblem();
            if (problem != null)
                throw new ArgumentException(problem, nameof(tuning));

            this.physics = physics;
            originals = tuning;
            this.ships = new ShipBody[ships.Count];
            for (var player = 0; player < ships.Count; player++)
                this.ships[player] = ships[player];
            before = new Vector3[ships.Count];
            match = new MatchState(ships.Count, this.tuning, model);
            Tune();
            TickSeconds = 1f / tuning.TicksPerSecond;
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

        /// <summary>0 when the Dash of this player is ready.</summary>
        public float DashSecondsLeft(int player) => match.DashTicksLeft(player) * TickSeconds;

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
                ApplyFlight(player, inputs[player]);

            for (var player = 0; player < ships.Length; player++)
                before[player] = ships[player].Position;
            physics.Simulate(TickSeconds);
            for (var player = 0; player < ships.Length; player++)
            {
                ships[player].UndoStepThroughWall(physics, before[player]);
                match.UpdateSpeed(player, ships[player].Velocity.magnitude);
            }
            match.EndTick();
            Tick++;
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
