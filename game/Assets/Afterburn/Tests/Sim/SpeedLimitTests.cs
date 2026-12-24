using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    public sealed class SpeedLimitTests
    {
        private const float SpeedTolerance = 0.01f;

        private static readonly ShipInput Switch = new ShipInput(default, toggleSpeedLimit: true);

        private static float Limit => FlightWorld.Tuning.SpeedLimit;
        [Test]
        public void DashesDoNotAddUpPastTheLimitNotEvenInAFall([Values] FlightModel model, [Values(0f, 70f)] float noseDown)
        {
            using var world = new FlightWorld(Quaternion.Euler(noseDown, 0f, 0f), model: model);
            Assert.That(HighestSpeed(world, 20f), Is.EqualTo(Limit).Within(SpeedTolerance));
        }

        [Test]
        public void DashesAddUpWithoutALimit([Values] FlightModel model, [Values] bool switchedOff)
        {
            using var world = new FlightWorld(model: model, tuning: switchedOff ? null : FlightModelTests.Unlimited());
            if (switchedOff)
                world.Step(Switch);
            Assert.That(world.Simulation.SpeedLimitOn, Is.False);
            Assert.That(HighestSpeed(world, 6f), Is.GreaterThan(Limit * 1.5f));
        }

        [Test]
        public void SwitchingItOnAboveTheLimitSlowsTheShipDownLittleByLittle([Values] bool enginesOff)
        {
            using var world = new FlightWorld(model: FlightModel.Rocket);
            world.Step(Switch);
            if (enginesOff)
                world.Step(new ShipInput(default, toggleEngines: true));
            world.Throw(Vector3.zero, Quaternion.identity, Vector3.forward * (Limit * 1.5f));

            world.Step(Switch);
            var speed = Limit * 1.5f;
            // With its Engines on, a Rocket coasts to a stop on top of that.
            var most = enginesOff ? 1.5f : 2.5f;
            for (var ticks = FlightWorld.Ticks(3f); ticks > 0; ticks--)
            {
                var now = world.Ship.Velocity.magnitude;
                Assert.That(speed - now, Is.InRange(-SpeedTolerance, most));
                speed = now;
                world.Step(ShipInput.None);
            }
            Assert.That(speed, Is.LessThanOrEqualTo(Limit + SpeedTolerance));
        }

        [Test]
        public void SwitchingItOffChangesNothingAtThatMoment()
        {
            using var switching = new FlightWorld();
            using var keeping = new FlightWorld();
            foreach (var world in new[] { switching, keeping })
            {
                world.Run(new ShipInput(new Numerics.Vector3(0f, 0f, 1f)), 1f);
                world.Step(new ShipInput(default, toggleEngines: true));
                world.Run(ShipInput.None, 1f);
            }
            switching.Step(Switch);
            keeping.Step(ShipInput.None);
            Assert.That(switching.Ship.Velocity, Is.EqualTo(keeping.Ship.Velocity));
            Assert.That(switching.Ship.Position, Is.EqualTo(keeping.Ship.Position));
        }

        [Test]
        public void SingleDashIsNotLimited([Values] FlightModel model)
        {
            using var limited = new FlightWorld(model: model);
            using var unlimited = new FlightWorld(model: model, tuning: FlightModelTests.Unlimited());
            foreach (var world in new[] { limited, unlimited })
                world.Run(new ShipInput(new Numerics.Vector3(0f, 0f, 1f)), 1.5f);
            for (var tick = 0; tick < FlightWorld.Ticks(1f); tick++)
            {
                var input = new ShipInput(new Numerics.Vector3(0f, 0f, 1f), dash: tick == 0);
                limited.Step(input);
                unlimited.Step(input);
                Assert.That(limited.Ship.Velocity, Is.EqualTo(unlimited.Ship.Velocity));
            }
        }

        [Test]
        public void SwitchingIsDeterministic()
        {
            Assert.That(FlyAndSwitch(), Is.EqualTo(FlyAndSwitch()));
        }

        [Test]
        public void LimitMustLeaveRoomForEveryModel()
        {
            var highest = FlightWorld.Tuning.SixAxis.MaxSpeed;
            Assert.That(FlightWorld.TuningWith(tuning => tuning.SpeedLimit = 0f).FindProblem(), Is.Null);
            Assert.That(FlightWorld.TuningWith(tuning => tuning.SpeedLimit = highest).FindProblem(), Is.Null);
            foreach (var bad in new[] { highest - 1f, -1f, float.NaN, float.PositiveInfinity })
            {
                var tuning = FlightWorld.TuningWith(_ => { });
                tuning.SpeedLimit = bad;
                Assert.That(tuning.FindProblem(), Does.Contain("SpeedLimit"), bad.ToString());
            }
        }

        private static float HighestSpeed(FlightWorld world, float seconds)
        {
            var highest = 0f;
            for (var tick = 0; tick < FlightWorld.Ticks(seconds); tick++)
            {
                world.Step(FlightModelTests.DashThenCut(tick));
                highest = Mathf.Max(highest, world.Ship.Velocity.magnitude);
            }
            return highest;
        }

        private static string FlyAndSwitch()
        {
            using var world = new FlightWorld(inTestRoom: true);
            for (var tick = 0; tick < FlightWorld.Ticks(20f); tick++)
            {
                var steering = FlightModelTests.Manoeuvre(tick);
                world.Step(new ShipInput(
                    steering.Move, steering.Yaw, steering.Pitch, tick % 242 == 2, tick % 240 == 0,
                    nextModel: tick % 500 == 499, toggleSpeedLimit: tick % 300 == 299,
                    stick: steering.Stick, rightTrigger: steering.RightTrigger, leftTrigger: steering.LeftTrigger));
            }
            // "R" keeps every bit, so this compares exact values and not rounded ones.
            return string.Join(" ", world.Ship.Position.ToString("R"), world.Ship.Rotation.ToString("R"),
                world.Ship.Velocity.ToString("R"), world.Ship.AngularVelocity.ToString("R"),
                world.Simulation.Model, world.Simulation.SpeedLimitOn);
        }
    }
}
