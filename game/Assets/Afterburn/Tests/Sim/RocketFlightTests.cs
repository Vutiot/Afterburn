using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    public sealed class RocketFlightTests
    {
        private const float SpeedTolerance = 0.01f;

        private static RocketTuning Tuning => FlightWorld.Tuning.Rocket;

        [Test]
        public void NothingCorrectsSidewaysMovement()
        {
            using var world = new FlightWorld(model: FlightModel.Rocket);
            world.Throw(Vector3.zero, Quaternion.identity, new Vector3(40f, 0f, 0f));
            world.Run(ShipInput.None, 1f);
            Assert.That(world.Ship.Velocity.x, Is.EqualTo(40f).Within(SpeedTolerance));
        }

        [Test]
        public void ShipFallsWithoutThrustEvenWithItsEnginesOn()
        {
            using var world = new FlightWorld(model: FlightModel.Rocket);
            world.Run(ShipInput.None, 1f);
            Assert.That(world.Ship.EnginesOn, Is.True);
            Assert.That(world.Ship.Velocity.y, Is.EqualTo(-Tuning.GravityWithEngines).Within(SpeedTolerance));
        }

        [Test]
        public void ThrustOnlyPushesAlongTheNose([Values(-1f, 1f)] float trigger)
        {
            var rotation = Quaternion.Euler(-70f, 40f, 25f);
            using var world = new FlightWorld(rotation, model: FlightModel.Rocket);
            world.Run(new ShipInput(
                default, keys: default(Numerics.Vector3), stick: new Numerics.Vector2(0f, 1f),
                rightTrigger: trigger, leftTrigger: -trigger), 0.5f);
            var thrust = trigger > 0f ? Tuning.ForwardThrust : -Tuning.ReverseThrust;
            var expected = (rotation * Vector3.forward * thrust + Vector3.down * Tuning.GravityWithEngines) * 0.5f;
            Assert.That(Vector3.Distance(world.Ship.Velocity, expected), Is.LessThan(SpeedTolerance));
        }

        [Test]
        public void ShipLoopsThroughTheVerticalWithoutAJump([Values(-1f, 1f)] float pitch, [Values(0f, 30f)] float roll)
        {
            using var world = new FlightWorld(Quaternion.Euler(0f, 0f, roll), model: FlightModel.Rocket);
            var turned = 0f;
            var turning = world.Ship.AngularVelocity;
            var wasUpsideDown = false;
            world.Run(new ShipInput(default, 0f, pitch), 2f, () =>
            {
                var change = Vector3.Distance(world.Ship.AngularVelocity, turning);
                Assert.That(change, Is.LessThan(Tuning.PitchAcceleration * 1.05f / FlightWorld.Tuning.TicksPerSecond));
                turning = world.Ship.AngularVelocity;
                Assert.That(turning.magnitude, Is.LessThanOrEqualTo(Tuning.MaxTurnSpeed + SpeedTolerance));
                turned += turning.magnitude * Mathf.Rad2Deg / FlightWorld.Tuning.TicksPerSecond;
                wasUpsideDown |= (world.Ship.Rotation * Vector3.up).y < -0.8f;
            });
            Assert.That(turned, Is.GreaterThan(400f));
            Assert.That(wasUpsideDown, Is.True);
            // The loop stays in one plane: the wings never move.
            Assert.That(Vector3.Angle(world.Ship.Rotation * Vector3.right, Quaternion.Euler(0f, 0f, roll) * Vector3.right),
                Is.LessThan(1f));
        }

        [Test]
        public void ShipRollsAllTheWayRoundToTheSideOfTheStick([Values(-1f, 1f)] float side)
        {
            using var world = new FlightWorld(model: FlightModel.Rocket);
            var roll = new ShipInput(default, stick: new Numerics.Vector2(side, 0f));
            world.Run(roll, 0.2f);
            Assert.That((world.Ship.Rotation * Vector3.right).y * side, Is.LessThan(0f), "The wing on that side goes down.");
            var wasUpsideDown = false;
            world.Run(roll, 1.5f, () => wasUpsideDown |= (world.Ship.Rotation * Vector3.up).y < -0.95f);
            Assert.That(wasUpsideDown, Is.True);
            Assert.That(Vector3.Angle(world.Ship.Rotation * Vector3.forward, Vector3.forward), Is.LessThan(0.5f));
        }

        [Test]
        public void ReleasedShipStaysUpsideDown()
        {
            var upsideDown = Quaternion.Euler(0f, 0f, 180f);
            using var world = new FlightWorld(upsideDown, model: FlightModel.Rocket);
            world.Run(ShipInput.None, 2f);
            Assert.That(Quaternion.Angle(world.Ship.Rotation, upsideDown), Is.LessThan(0.1f));
        }

        /// <summary>The same movement of the mouse, from as fast as it can be used to slow.</summary>
        [Test]
        public void MouseTurnsAsFarHoweverFastItMoves([Values(0.4f, 1f, 3f)] float seconds, [Values] bool pitches)
        {
            const float asked = 90f;
            var fullTurn = FlightModels.Of(FlightModel.Rocket).TurnSpeed(0f, FlightWorld.Tuning);
            var share = asked / seconds / (pitches ? fullTurn.Y : fullTurn.X);
            Assert.That(share, Is.LessThan(1f));
            using var world = new FlightWorld(model: FlightModel.Rocket);
            world.Run(new ShipInput(
                default, pitches ? 0f : share, pitches ? share : 0f, heldTurn: Numerics.Vector2.Zero), seconds);
            world.Run(ShipInput.None, 5f);
            Assert.That(Vector3.Angle(world.Ship.Rotation * Vector3.forward, Vector3.forward), Is.EqualTo(asked).Within(0.5f));
        }

        [Test]
        public void DampingStopsATurnLittleByLittle()
        {
            using var world = new FlightWorld(model: FlightModel.Rocket);
            world.Run(new ShipInput(default, 1f), 0.4f);
            var full = world.Ship.AngularVelocity.y;
            Assert.That(full, Is.EqualTo(Tuning.YawAcceleration * 0.4f).Within(0.05f));
            world.Run(ShipInput.None, 1f / Tuning.YawDamping);
            Assert.That(world.Ship.AngularVelocity.y, Is.EqualTo(full / 2.718f).Within(0.05f));
        }

        [Test]
        public void ShipCanLeaveTheFloorWhateverWayUpItLanded([Values(0f, 90f, 180f)] float roll)
        {
            using var world = new FlightWorld(Quaternion.Euler(0f, 0f, roll), inTestRoom: true, model: FlightModel.Rocket);
            world.Throw(new Vector3(0f, 6f, -180f), Quaternion.Euler(0f, 0f, roll), Vector3.down * 20f);
            world.Run(ShipInput.None, 4f);
            Assert.That(world.Ship.Position.y, Is.LessThan(3f), "It does not lie on the floor.");
            // Off its side first, then the nose away from the floor.
            world.Run(new ShipInput(default, stick: new Numerics.Vector2(roll == 90f ? 1f : 0f, 0f)), 0.3f);
            for (var tick = 0; tick < FlightWorld.Ticks(2f); tick++)
                world.Step(FlightModelTests.ClimbInARocket(world.Ship));
            Assert.That(world.Ship.Position.y, Is.GreaterThan(10f));
        }
    }
}
