using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    public sealed class GripDriftFlightTests
    {
        private const float SpeedTolerance = 0.01f;
        private const float DriftOnly = 0.4f;

        private static GripDriftTuning Tuning => FlightWorld.Tuning.GripDrift;

        [Test]
        public void VelocityTurnsToTheNoseAndMoreSlowlyInADrift()
        {
            Assert.That(AngleAfter(0.3f, leftTrigger: 0f), Is.LessThan(12f));
            Assert.That(AngleAfter(0.3f, leftTrigger: DriftOnly), Is.InRange(45f, 60f));
        }

        [Test]
        public void GripComesBackAfterADrift()
        {
            using var world = new FlightWorld(model: FlightModel.GripDrift);
            world.Throw(Vector3.zero, Quaternion.identity, Quaternion.Euler(0f, 60f, 0f) * Vector3.forward * 60f);
            world.Run(Trigger(DriftOnly), 0.3f);
            var drifting = Angle(world.Ship);
            world.Run(ShipInput.None, Tuning.GripReturnSeconds / 3f);
            Assert.That(Angle(world.Ship), Is.GreaterThan(drifting * 0.85f), "The grip came back at once.");
            world.Run(ShipInput.None, 0.5f);
            Assert.That(Angle(world.Ship), Is.LessThan(5f));
        }

        [Test]
        public void DriftTurnsFasterAndPushesLess()
        {
            using var gripping = Coasting(45f);
            using var drifting = Coasting(45f);
            gripping.Run(new ShipInput(default, 1f), 0.1f);
            drifting.Run(new ShipInput(default, 1f, leftTrigger: DriftOnly), 0.1f);
            Assert.That(drifting.Ship.AngularVelocity.y,
                Is.EqualTo(gripping.Ship.AngularVelocity.y * Tuning.DriftTurn).Within(0.05f));

            gripping.Step(new ShipInput(default, rightTrigger: 1f));
            Assert.That(gripping.Ship.Thrust, Is.EqualTo(1f));
            drifting.Step(new ShipInput(default, rightTrigger: 1f, leftTrigger: DriftOnly));
            Assert.That(drifting.Ship.Thrust, Is.EqualTo(Tuning.DriftThrust));
        }

        [Test]
        public void DriftIsShownExactlyWhileTheShipDrifts()
        {
            using var world = Coasting(45f);
            Step(Trigger(Tuning.DriftTrigger * 0.9f), false);
            Step(Trigger(DriftOnly), true);
            Step(Trigger(1f), true);
            Step(ShipInput.None, false);
            Step(new ShipInput(new Numerics.Vector3(0f, -1f, 0f)), true);

            // The trigger alone does not tell: neither cut Engines nor another flight model drift.
            Step(new ShipInput(default, toggleEngines: true, leftTrigger: DriftOnly), false);
            Step(Trigger(DriftOnly), false);
            Step(new ShipInput(default, toggleEngines: true, leftTrigger: DriftOnly), true);
            Step(new ShipInput(default, nextModel: true, leftTrigger: DriftOnly), false);
            Assert.That(world.Simulation.Model, Is.EqualTo(FlightModel.Hover));

            void Step(ShipInput input, bool drifts)
            {
                world.Step(input);
                Assert.That(world.Ship.Drifting, Is.EqualTo(drifts));
            }
        }

        [TestCase(0f, 0.60f)]
        [TestCase(45f, 1f)]
        [TestCase(80f, 0.55f)]
        [TestCase(150f, 0.55f)]
        public void TurningDependsOnTheSpeed(float speed, float share) =>
            Assert.That(FlightModels.Of(FlightModel.GripDrift).TurnSpeed(speed, FlightWorld.Tuning).X,
                Is.EqualTo(Tuning.YawSpeed * share).Within(0.01f));

        [Test]
        public void TriggerBrakesHarderTheFurtherItIsPulled()
        {
            Assert.That(SpeedAfterASecond(Trigger(0f)), Is.EqualTo(60f * Mathf.Exp(-1f / Tuning.CoastSeconds)).Within(0.1f));
            Assert.That(SpeedAfterASecond(Trigger(DriftOnly)), Is.EqualTo(60f * Mathf.Exp(-1f / Tuning.CoastSeconds)).Within(0.1f));
            Assert.That(SpeedAfterASecond(Trigger(0.51f)), Is.EqualTo(60f * Mathf.Exp(-1f / Tuning.LightBrakeSeconds)).Within(1f));
            Assert.That(SpeedAfterASecond(Trigger(1f)), Is.EqualTo(60f * Mathf.Exp(-1f / Tuning.FullBrakeSeconds)).Within(0.1f));
            // The key for down only drifts, the key for back also brakes.
            Assert.That(SpeedAfterASecond(new ShipInput(new Numerics.Vector3(0f, -1f, 0f))),
                Is.EqualTo(SpeedAfterASecond(Trigger(DriftOnly))).Within(SpeedTolerance));
            Assert.That(SpeedAfterASecond(new ShipInput(new Numerics.Vector3(0f, 0f, -1f))),
                Is.EqualTo(SpeedAfterASecond(Trigger(1f))).Within(SpeedTolerance));
        }

        [Test]
        public void SlowShipHangsInTheAirWhateverItsNoseDoes([Values(-60f, 0f, 60f)] float noseUp)
        {
            using var world = new FlightWorld(Quaternion.Euler(-noseUp, 0f, 0f), model: FlightModel.GripDrift);
            world.Run(new ShipInput(default, 1f), 5f);
            Assert.That(world.Ship.Position.magnitude, Is.LessThan(0.01f));
        }

        [Test]
        public void BothSticksAndTheirKeysSteer()
        {
            foreach (var input in new[]
            {
                new ShipInput(default, 1f), new ShipInput(default, stick: new Numerics.Vector2(1f, 0f)),
                new ShipInput(new Numerics.Vector3(1f, 0f, 0f)),
            })
            {
                using var world = new FlightWorld(model: FlightModel.GripDrift);
                world.Run(input, 0.5f);
                Assert.That(world.Ship.AngularVelocity.y * Mathf.Rad2Deg, Is.EqualTo(Tuning.YawSpeed * Tuning.TurnAtRest).Within(2f));
            }
        }

        private static float AngleAfter(float seconds, float leftTrigger)
        {
            using var world = Coasting(0f);
            world.Throw(Vector3.zero, Quaternion.identity, Quaternion.Euler(0f, 60f, 0f) * Vector3.forward * 60f);
            world.Run(Trigger(leftTrigger), seconds);
            return Angle(world.Ship);
        }

        private static float SpeedAfterASecond(ShipInput input)
        {
            using var world = Coasting(60f);
            world.Run(input, 1f);
            return world.Ship.Velocity.magnitude;
        }

        private static FlightWorld Coasting(float speed)
        {
            var world = new FlightWorld(model: FlightModel.GripDrift);
            world.Throw(Vector3.zero, Quaternion.identity, Vector3.forward * speed);
            return world;
        }

        private static ShipInput Trigger(float pull) => new ShipInput(default, leftTrigger: pull);

        private static float Angle(ShipBody ship) => Vector3.Angle(ship.Rotation * Vector3.forward, ship.Velocity);
    }
}
