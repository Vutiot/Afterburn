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

        /// <param name="ships">One per player; a player's ID is the index.</param>
        public MatchSimulation(PhysicsScene physics, GameTuningData tuning, IReadOnlyList<ShipBody> ships)
        {
            if (!physics.IsValid())
                throw new ArgumentException("The physics scene is not valid.", nameof(physics));
            if (physics == Physics.defaultPhysicsScene && Physics.simulationMode != SimulationMode.Script)
                throw new InvalidOperationException("Physics must use SimulationMode.Script, or Unity would also step it.");
            if (tuning.TicksPerSecond <= 0)
                throw new ArgumentException("TicksPerSecond must be positive.", nameof(tuning));
            var problem = tuning.Flight.FindProblem();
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
            TickSeconds = 1f / tuning.TicksPerSecond;
        }

        public long Tick { get; private set; }
        public float TickSeconds { get; }
        public IReadOnlyList<ShipBody> Ships => ships;

        /// <summary>Advances the game by one tick, with one input per player.</summary>
        public void Step(IReadOnlyList<ShipInput> inputs)
        {
            if (inputs.Count != ships.Length)
                throw new ArgumentException($"Expected {ships.Length} inputs, got {inputs.Count}.", nameof(inputs));

            for (var player = 0; player < ships.Length; player++)
                ApplyFlight(ships[player], inputs[player]);

            physics.Simulate(TickSeconds);
            Tick++;
        }

        private void ApplyFlight(ShipBody ship, in ShipInput input)
        {
            if (input.ToggleEngines)
                ship.ToggleEngines();

            var rotation = ship.Rotation.ToNumerics();
            if (ship.EnginesOn)
            {
                var fallSpeed = ship.FallSpeed;
                ship.Accelerate(HoverFlight.LinearAcceleration(
                    input, rotation, ship.Velocity.ToNumerics(), ref fallSpeed, tuning.Flight, TickSeconds).ToUnity());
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
