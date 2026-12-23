using System;
using Afterburn.Rules;
using Afterburn.Sim;
using UnityEngine;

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
        private float unspentSeconds;

        public TickRunner(MatchSimulation simulation, PlayerControls controls, GameTuningData tuning)
        {
            this.simulation = simulation;
            this.controls = controls;
            this.tuning = tuning;
        }

        /// <summary>How much of the next tick has already passed, from 0 to 1.</summary>
        public float Blend => Mathf.Clamp01(unspentSeconds / simulation.TickSeconds);

        /// <summary>Runs the ticks that fit in a frame. Time left over counts for the next frame.</summary>
        public void RunFrame(float seconds, Action afterEachTick)
        {
            unspentSeconds += seconds;
            var ticks = Mathf.FloorToInt(unspentSeconds / simulation.TickSeconds);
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
            unspentSeconds -= ticks * simulation.TickSeconds;
        }
    }
}
