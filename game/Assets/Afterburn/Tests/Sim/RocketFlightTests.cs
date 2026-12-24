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
        public void ShipHoldsItsHeightWhateverItsNoseDoes([Values(-60f, 0f, 60f)] float noseUp)
        {
            using var world = new FlightWorld(Quaternion.Euler(-noseUp, 0f, 0f), model: FlightModel.Rocket);
            world.Run(new ShipInput(default, 1f), 5f);
            Assert.That(world.Ship.Position.magnitude, Is.LessThan(0.01f));
        }

        [Test]
        public void ThrustOnlyPushesAlongTheNose()
        {
            var rotation = Quaternion.Euler(-70f, 40f, 0f);
            using var world = new FlightWorld(rotation, model: FlightModel.Rocket);
            world.Run(new ShipInput(default, stick: new Numerics.Vector2(0f, 1f), rightTrigger: 1f), 0.3f);
            Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(30f));
            Assert.That(Vector3.Angle(world.Ship.Velocity, rotation * Vector3.forward), Is.LessThan(0.1f));
        }

        [Test]
        public void BrakeStopsTheShipAndNeverSendsItBack([Values(0f, 90f, 180f)] float noseAside)
        {
            using var world = new FlightWorld(model: FlightModel.Rocket);
            world.Throw(Vector3.zero, Quaternion.Euler(0f, noseAside, 0f), Vector3.forward * Tuning.MaxSpeed);
            world.Run(new ShipInput(default, leftTrigger: 1f), 3f, () =>
                Assert.That(world.Ship.Velocity.z, Is.GreaterThanOrEqualTo(-SpeedTolerance)));
            Assert.That(world.Ship.Velocity.magnitude, Is.LessThan(SpeedTolerance));
        }

        [Test]
        public void TurnStartsAtOnceAndStopsWithoutSwingingBack([Values(-1f, 1f)] float side)
        {
            using var world = new FlightWorld(model: FlightModel.Rocket);
            var full = Tuning.YawSpeed * Mathf.Deg2Rad;
            world.Run(new ShipInput(default, side), 0.15f);
            Assert.That(world.Ship.AngularVelocity.y * side, Is.EqualTo(full).Within(6f).Percent);
            world.Run(ShipInput.None, 0.15f, () =>
                Assert.That(world.Ship.AngularVelocity.y * side, Is.GreaterThanOrEqualTo(0f)));
            Assert.That(world.Ship.AngularVelocity.y * side, Is.LessThan(full * 0.06f));
        }

        [Test]
        public void MovementFollowsTheNoseLaterThanInGripAndDrift()
        {
            using var rocket = new FlightWorld(model: FlightModel.Rocket);
            using var grip = new FlightWorld(model: FlightModel.GripDrift);
            foreach (var world in new[] { rocket, grip })
                world.Throw(Vector3.zero, Quaternion.identity, Quaternion.Euler(0f, 60f, 0f) * Vector3.forward * 60f);
            for (var part = 1; part <= 4; part++)
            {
                rocket.Run(ShipInput.None, 0.2f);
                grip.Run(ShipInput.None, 0.2f);
                Assert.That(OffTheNose(rocket), Is.GreaterThan(OffTheNose(grip) + 5f), $"Part {part}.");
            }
            Assert.That(OffTheNose(rocket), Is.InRange(15f, 30f));
            rocket.Run(ShipInput.None, 1.6f);
            Assert.That(OffTheNose(rocket), Is.LessThan(5f));

            static float OffTheNose(FlightWorld world) => Vector3.Angle(world.Ship.Velocity, Vector3.forward);
        }

        /// <summary>A quick way out of a fight, so it must not end like a drift.</summary>
        [Test]
        public void DashBackwardsGoesOnUntilThePlayerPushes()
        {
            using var world = new FlightWorld(model: FlightModel.Rocket);
            world.Step(new ShipInput(default, dash: true, stick: new Numerics.Vector2(0f, -1f)));
            world.Run(ShipInput.None, 1f);
            Assert.That(world.Ship.Velocity.z, Is.LessThan(-Tuning.MaxSpeed / 2f));
            Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(-world.Ship.Velocity.z).Within(SpeedTolerance));
            world.Run(new ShipInput(default, rightTrigger: 1f), 0.7f);
            Assert.That(world.Ship.Velocity.z, Is.GreaterThan(0f));
        }

        [Test]
        public void ShipLoopsThroughTheVerticalWithoutAJump([Values(-1f, 1f)] float pitch, [Values(0f, 30f)] float roll)
        {
            using var world = new FlightWorld(Quaternion.Euler(0f, 0f, roll), model: FlightModel.Rocket);
            var full = Tuning.PitchSpeed * Mathf.Deg2Rad;
            var loop = new ShipInput(default, 0f, pitch);
            world.Run(loop, 0.4f);
            var wasUpsideDown = false;
            world.Run(loop, 360f / Tuning.PitchSpeed, () =>
            {
                Assert.That(world.Ship.AngularVelocity.magnitude, Is.EqualTo(full).Within(0.1f).Percent);
                wasUpsideDown |= (world.Ship.Rotation * Vector3.up).y < -0.8f;
            });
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
        public void StickIsFineAroundItsMiddleAndFullAtItsEdge()
        {
            Assert.That(ShareOfFullTurn(0.1f, 0.1f), Is.InRange(0.04f, 0.08f));
            Assert.That(ShareOfFullTurn(0.5f, 0.5f), Is.InRange(0.25f, 0.45f));
            Assert.That(ShareOfFullTurn(1f, 1f), Is.EqualTo(1f).Within(0.001f));
            Assert.That(ShareOfFullTurn(-0.5f, -0.5f), Is.EqualTo(-ShareOfFullTurn(0.5f, 0.5f)).Within(0.001f));
            Assert.That(ShareOfFullTurn(0.5f, 0f), Is.EqualTo(0.5f).Within(0.001f), "The mouse is fine as it is.");

            static float ShareOfFullTurn(float yaw, float held)
            {
                using var world = new FlightWorld(model: FlightModel.Rocket);
                world.Run(new ShipInput(default, yaw, heldTurn: new Numerics.Vector2(held, 0f)), 1f);
                return world.Ship.AngularVelocity.y / (Tuning.YawSpeed * Mathf.Deg2Rad);
            }
        }

        [Test]
        public void StickAtItsEdgeTurnsAtFullSpeedInAnyDirection([Values(0f, 20f, 45f, 70f, 90f, 225f)] float angle)
        {
            var stick = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            using var world = new FlightWorld(model: FlightModel.Rocket);
            world.Run(new ShipInput(default, stick.x, stick.y), 0.5f);
            var turning = Quaternion.Inverse(world.Ship.Rotation) * world.Ship.AngularVelocity * Mathf.Rad2Deg;
            var full = new Vector2(turning.y / Tuning.YawSpeed, -turning.x / Tuning.PitchSpeed);
            Assert.That(Vector2.Distance(full, stick), Is.LessThan(0.01f));
        }

        /// <summary>The same movement of the mouse, from as fast as it can be used to slow.</summary>
        [Test]
        public void MouseTurnsAsFarHoweverFastItMoves([Values(0.7f, 1f, 3f)] float seconds, [Values] bool pitches)
        {
            const float asked = 90f;
            var fullTurn = FlightModels.Of(FlightModel.Rocket).TurnSpeed(0f, FlightWorld.Tuning);
            var share = asked / seconds / (pitches ? fullTurn.Y : fullTurn.X);
            Assert.That(share, Is.LessThan(1f));
            using var world = new FlightWorld(model: FlightModel.Rocket);
            world.Run(new ShipInput(
                default, pitches ? 0f : share, pitches ? share : 0f, heldTurn: Numerics.Vector2.Zero), seconds);
            world.Run(ShipInput.None, 1f);
            Assert.That(Vector3.Angle(world.Ship.Rotation * Vector3.forward, Vector3.forward), Is.EqualTo(asked).Within(0.5f));
        }

        [Test]
        public void WingsBecomeLevelAfterAWhileWithoutTurningTheNose(
            [Values(-130f, -45f, 30f, 90f)] float roll, [Values(-50f, 0f)] float noseDown)
        {
            var rotation = Quaternion.Euler(noseDown, 50f, roll);
            using var world = AfterATurn(rotation);
            // Pushing on is no reason to stay tilted.
            var pushing = new ShipInput(default, rightTrigger: 1f);
            world.Run(pushing, Tuning.LevelingAfter - 0.05f);
            Assert.That(Quaternion.Angle(world.Ship.Rotation, rotation), Is.LessThan(0.1f), "It did not wait.");
            world.Run(pushing, 9f, () => Assert.That(
                world.Ship.AngularVelocity.magnitude * Mathf.Rad2Deg, Is.LessThanOrEqualTo(Tuning.LevelingSpeed)));
            Assert.That(FlightTasks.OffLevel(world.Ship), Is.LessThan(1f));
            Assert.That(Vector3.Angle(FlightTasks.Nose(world.Ship), rotation * Vector3.forward), Is.LessThan(0.1f));
        }

        [Test]
        public void ShipThatFliesUpsideDownOrStraightUpStaysSo(
            [Values(-90f, -89f, 90f)] float noseDown, [Values(0f, 60f, 180f)] float roll)
        {
            foreach (var rotation in new[] { Quaternion.Euler(noseDown, 0f, roll), Quaternion.Euler(20f, 0f, 150f + roll / 3f) })
            {
                using var world = AfterATurn(rotation);
                world.Run(ShipInput.None, Tuning.LevelingAfter + 2f);
                Assert.That(Quaternion.Angle(world.Ship.Rotation, rotation), Is.LessThan(3f));
            }
        }

        [Test]
        public void TurnOnItsSideIsNeverLevelledAndNeitherIsAnythingWhenSwitchedOff()
        {
            var side = Quaternion.Euler(0f, 0f, 90f);
            using var turning = AfterATurn(side);
            turning.Run(new ShipInput(default, 0f, 0.3f), 4f, () =>
                Assert.That(FlightTasks.OffLevel(turning.Ship), Is.EqualTo(90f).Within(1f)));

            using var off = AfterATurn(side, FlightWorld.TuningWith(tuning => tuning.Rocket.LevelingSpeed = 0f));
            off.Run(ShipInput.None, 5f);
            Assert.That(Quaternion.Angle(off.Ship.Rotation, side), Is.LessThan(0.1f));
        }

        [Test]
        public void ShipCanLeaveTheFloorWhateverWayUpItLanded([Values(0f, 90f, 180f)] float roll)
        {
            var toggle = new ShipInput(default, toggleEngines: true);
            using var world = new FlightWorld(inTestRoom: true, model: FlightModel.Rocket);
            world.Step(toggle);
            world.Throw(new Vector3(0f, 6f, -180f), Quaternion.Euler(0f, 0f, roll), Vector3.down * 20f);
            world.Run(ShipInput.None, 4f);
            Assert.That(world.Ship.Position.y, Is.LessThan(3f), "It does not lie on the floor.");
            world.Step(toggle);
            var pilot = new SimulatedPilot(world, new SimulatedPilot.Habits { Eagerness = 1.2f, Restraint = 0.15f });
            for (var tick = 0; tick < FlightWorld.Ticks(3f); tick++)
                pilot.Point(Vector3.up, tick < FlightWorld.Ticks(1.5f) ? 0f : 1f);
            Assert.That(world.Ship.Position.y, Is.GreaterThan(30f));
        }

        /// <summary>In this rotation, right after the player let go of a stick.</summary>
        private static FlightWorld AfterATurn(Quaternion rotation, GameTuningData tuning = null)
        {
            var world = new FlightWorld(model: FlightModel.Rocket, tuning: tuning);
            world.Step(new ShipInput(default, 0.01f));
            world.Throw(Vector3.zero, rotation, Vector3.zero);
            return world;
        }
    }
}
