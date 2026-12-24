using System;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    public sealed class MatchSimulationTests
    {
        private static readonly Action<GameTuningData>[] Mistakes =
        {
            tuning => tuning.TicksPerSecond = 0,
            tuning => tuning.Flight.MaxSpeed = 0f,
            tuning => tuning.Dash.Speed = float.NaN,
            tuning => tuning.KeptSpeed.LettingGo = 0f,
            tuning => tuning.Supersonic.HoldSeconds = -1f,
            tuning => tuning.SupersonicEffect.TrailWidth = float.NaN,
            tuning => tuning.Controls.RightTriggerFullFrom = 0f,
            tuning => tuning.Controls.LeftTriggerFrom = 1f,
            // Alone these pass, but a tick corrects at most the whole error, however high the response.
            tuning => { tuning.TicksPerSecond = 15; tuning.Flight.TurnResponse = 1000f; },
        };

        [Test]
        public void TuningThatBreaksTheGameIsRefused([NUnit.Framework.Range(0, 8)] int mistake)
        {
            var tuning = FlightWorld.TuningWith(Mistakes[mistake]);
            var refusal = Assert.Throws<ArgumentException>(() => new FlightWorld(tuning: tuning));
            Assert.That(refusal.Message, Is.Not.Empty);
        }

        [Test]
        public void DashStaysFiniteWhenThrustCouldStopItWithinATick()
        {
            using var world = new FlightWorld(tuning: FlightWorld.TuningWith(tuning =>
            {
                // Ticks of an exact length in binary, so that stopping leaves exactly 0.
                tuning.TicksPerSecond = 128;
                tuning.Flight.MoveResponse = 1000f;
                tuning.Flight.Acceleration = tuning.Flight.Braking = 1e6f;
            }));
            world.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), dash: true));
            var speed = world.Ship.Velocity.magnitude;
            world.Step(ShipInput.None);
            Assert.That(world.Ship.Velocity.magnitude, Is.InRange(speed * 0.9f, speed));
        }

        [Test]
        public void EachPlayerHasTheirOwnShipEnginesAndDash([Values(0, 1)] int player)
        {
            using var world = new FlightWorld(ships: 2);
            var ships = world.Simulation.Ships;
            var other = 1 - player;
            var start = ships[other].Position;
            var inputs = new ShipInput[2];

            inputs[player] = new ShipInput(new Numerics.Vector3(1f, 0f, 0f), dash: true);
            world.Simulation.Step(inputs);
            Assert.That(ships[player].Velocity.x, Is.GreaterThan(FlightWorld.Tuning.Flight.MaxSpeed));
            Assert.That(world.Simulation.DashSecondsLeft(player), Is.GreaterThan(0f));
            Assert.That(world.Simulation.DashSecondsLeft(other), Is.EqualTo(0f));

            inputs[player] = new ShipInput(default, toggleEngines: true);
            world.Simulation.Step(inputs);
            Assert.That(ships[player].EnginesOn, Is.False);
            Assert.That(ships[other].EnginesOn, Is.True);
            Assert.That(ships[other].Velocity, Is.EqualTo(Vector3.zero));
            Assert.That(ships[other].Position, Is.EqualTo(start));

            // The other player's Dash is still ready, whatever this one has used.
            inputs[player] = ShipInput.None;
            inputs[other] = new ShipInput(new Numerics.Vector3(0f, 0f, 1f), dash: true);
            world.Simulation.Step(inputs);
            Assert.That(ships[other].Velocity.z, Is.GreaterThan(FlightWorld.Tuning.Flight.MaxSpeed));
            Assert.That(ships[player].EnginesOn, Is.False, "Only its own Dash may relight it.");
        }
    }
}
