using System;
using Afterburn.Rules;
using Afterburn.Sim;

namespace Afterburn.Client
{
    /// <summary>
    /// Runs the simulation in real time for one local player. Depending on the frame rate, a frame
    /// runs no tick, one or several.
    /// </summary>
    public sealed class TickRunner
    {
        private readonly MatchSimulation simulation;
        private readonly PlayerControls controls;
        private readonly GameTuningData tuning;
        private readonly ShipInput[] inputs = new ShipInput[1];
        private readonly TickClock clock;

        public TickRunner(MatchSimulation simulation, PlayerControls controls, GameTuningData tuning)
        {
            this.simulation = simulation;
            this.controls = controls;
            this.tuning = tuning;
            clock = new TickClock(simulation.TickSeconds);
        }

        /// <summary>How much of the next tick has already passed, from 0 to 1.</summary>
        public float Blend => clock.Blend;

        /// <summary>Runs the ticks that fit in a frame. Time left over counts for the next frame.</summary>
        public void RunFrame(float seconds, Action afterEachTick)
        {
            var ticks = clock.Take(seconds);
            if (ticks <= 0)
                return;

            inputs[0] = controls.Read(
                tuning, ticks * simulation.TickSeconds, simulation.Model, simulation.Ships[0].Velocity.magnitude);
            for (var i = 0; i < ticks; i++)
            {
                simulation.Step(inputs);
                inputs[0] = inputs[0].WithoutPresses();
                afterEachTick();
            }
        }
    }
}
