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
        private readonly GameTuningData tuning;
        private readonly ShipBody[] ships;
        private readonly MatchState match;

        /// <param name="ships">One per player; a player's ID is the index.</param>
        public MatchSimulation(PhysicsScene physics, GameTuningData tuning, IReadOnlyList<ShipBody> ships)
        {
            if (!physics.IsValid())
                throw new ArgumentException("The physics scene is not valid.", nameof(physics));
            if (physics == Physics.defaultPhysicsScene && Physics.simulationMode != SimulationMode.Script)
                throw new InvalidOperationException("Physics must use SimulationMode.Script, or Unity would also step it.");
            if (tuning.TicksPerSecond <= 0)
                throw new ArgumentException("TicksPerSecond must be positive.", nameof(tuning));
            var problem = tuning.Flight.FindProblem() ?? tuning.Dash.FindProblem();
            if (problem != null)
                throw new ArgumentException(problem, nameof(tuning));

            this.physics = physics;
            this.tuning = tuning;
            this.ships = new ShipBody[ships.Count];
            for (var player = 0; player < ships.Count; player++)
            {
                this.ships[player] = ships[player];
                this.ships[player].ResistSpin(tuning.Flight.SpinResistance);
            }
            match = new MatchState(ships.Count, tuning);
            TickSeconds = 1f / tuning.TicksPerSecond;
        }

        public long Tick { get; private set; }
        public float TickSeconds { get; }
        public IReadOnlyList<ShipBody> Ships => ships;

        /// <summary>0 when the Dash of this player is ready.</summary>
        public float DashSecondsLeft(int player) => match.DashTicksLeft(player) * TickSeconds;

        /// <summary>Advances the game by one tick, with one input per player.</summary>
        public void Step(IReadOnlyList<ShipInput> inputs)
        {
            if (inputs.Count != ships.Length)
                throw new ArgumentException($"Expected {ships.Length} inputs, got {inputs.Count}.", nameof(inputs));

            for (var player = 0; player < ships.Length; player++)
                ApplyFlight(player, inputs[player]);

            physics.Simulate(TickSeconds);
            match.EndTick();
            Tick++;
        }

        private void ApplyFlight(int player, in ShipInput input)
        {
            var ship = ships[player];
            if (input.ToggleEngines)
                ship.SwitchEngines(!ship.EnginesOn);

            var rotation = ship.Rotation.ToNumerics();
            var velocity = ship.Velocity.ToNumerics();
            if (input.Dash && match.TryDash(player))
            {
                ship.SwitchEngines(true);
                var push = Dash.Push(input, rotation, tuning.Dash);
                ship.Push(push.ToUnity());
                // Physics adds the push later in this tick, but thrust must already take it into account.
                velocity += push;
            }

            if (ship.EnginesOn)
            {
                var fallSpeed = ship.FallSpeed;
                ship.Accelerate(HoverFlight.LinearAcceleration(
                    input, rotation, velocity, ref fallSpeed, tuning.Flight, TickSeconds).ToUnity());
                ship.FallSpeed = fallSpeed;
            }
            else
            {
                ship.Accelerate(Vector3.down * tuning.Flight.Gravity);
            }
            ship.AccelerateTurn(HoverFlight.AngularAcceleration(
                input, rotation, ship.AngularVelocity.ToNumerics(), tuning.Flight, TickSeconds).ToUnity());
        }
    }
}
