using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    public sealed class SixAxisFlightTests
    {
        [TestCase(0f, 0f, 1f, 80f)]
        [TestCase(1f, 0f, 0f, 45f)]
        [TestCase(0f, -1f, 0f, 45f)]
        [TestCase(1f, 0f, 1f, 91f)]
        [TestCase(1f, 1f, 1f, 101f)]
        public void EveryAxisAddsItsOwnSpeed(float x, float y, float z, float expected)
        {
            using var world = new FlightWorld(model: FlightModel.SixAxis);
            world.Run(new ShipInput(new Numerics.Vector3(x, y, z)), 3f);
            Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(expected).Within(1.5f));
        }

        [Test]
        public void RoundStickReachesFullStrengthOnBothAxes()
        {
            using var stick = new FlightWorld(model: FlightModel.SixAxis);
            using var keys = new FlightWorld(model: FlightModel.SixAxis);
            var diagonal = Mathf.Sqrt(0.5f);
            stick.Run(new ShipInput(default, stick: new Numerics.Vector2(diagonal, diagonal), rightTrigger: 1f), 2f);
            keys.Run(new ShipInput(Numerics.Vector3.One), 2f);
            Assert.That(Vector3.Distance(stick.Ship.Velocity, keys.Ship.Velocity), Is.LessThan(0.01f));
        }

        [Test]
        public void ReleasedShipGlidesForAboutASecondThenStops()
        {
            using var world = new FlightWorld(model: FlightModel.SixAxis);
            world.Run(new ShipInput(new Numerics.Vector3(0f, 0f, 1f)), 3f);
            var top = world.Ship.Velocity.magnitude;
            world.Run(ShipInput.None, 0.35f);
            Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(top * 0.3f));
            world.Run(ShipInput.None, 0.85f);
            Assert.That(world.Ship.Velocity.magnitude, Is.InRange(top * 0.02f, top * 0.05f));
            world.Run(ShipInput.None, 4f);
            Assert.That(world.Ship.Velocity.magnitude, Is.LessThan(0.01f));
        }

        [Test]
        public void ShipDriftsInATurn()
        {
            using var world = new FlightWorld(model: FlightModel.SixAxis);
            world.Run(new ShipInput(new Numerics.Vector3(0f, 0f, 1f)), 3f);
            world.Run(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), 1f), 0.4f);
            var nose = world.Ship.Rotation * Vector3.forward;
            Assert.That(Vector3.Angle(nose, world.Ship.Velocity), Is.GreaterThan(30f));
        }

        [Test]
        public void TurningHasInertia()
        {
            var full = FlightWorld.Tuning.SixAxis.YawSpeed * Mathf.Deg2Rad;
            using var world = new FlightWorld(model: FlightModel.SixAxis);
            world.Run(new ShipInput(default, 1f), FlightWorld.Tuning.SixAxis.TurnSeconds);
            Assert.That(world.Ship.AngularVelocity.y, Is.InRange(full * 0.55f, full * 0.7f));
            world.Run(new ShipInput(default, 1f), 1f);
            Assert.That(world.Ship.AngularVelocity.y, Is.EqualTo(full).Within(full * 0.01f));
        }

        [Test]
        public void NoseStopsAtThePitchLimit([Values(-1f, 1f)] float pitch)
        {
            using var world = new FlightWorld(model: FlightModel.SixAxis);
            var highest = 0f;
            world.Run(new ShipInput(default, 0f, pitch), 3f, () =>
                highest = Mathf.Max(highest, Mathf.Asin((world.Ship.Rotation * Vector3.forward).y * pitch) * Mathf.Rad2Deg));
            Assert.That(highest, Is.InRange(FlightWorld.Tuning.SixAxis.MaxPitch - 1f, FlightWorld.Tuning.SixAxis.MaxPitch + 4f));
        }
    }
}
