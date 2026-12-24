using System.Collections.Generic;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;

namespace Afterburn.Sim.Tests
{
    public sealed class FollowCameraTests
    {
        private const float FrameSeconds = 1f / 60f;
        private FollowCamera follow;
        private Transform target;

        private static GameTuningData Tuning => FlightWorld.Tuning;

        [SetUp]
        public void Create()
        {
            follow = new GameObject("Camera", typeof(Camera), typeof(FollowCamera)).GetComponent<FollowCamera>();
            target = new GameObject("Target").transform;
            follow.Snap(target, Tuning.Camera);
        }

        [TearDown]
        public void Destroy()
        {
            Object.DestroyImmediate(follow.gameObject);
            Object.DestroyImmediate(target.gameObject);
        }

        /// <summary>The game's own flight keeps the view it had before the other models came.</summary>
        [Test]
        public void ViewOfTheGamesOwnFlightIsUnchanged()
        {
            var heading = Vector3.forward;
            for (var frame = 0; frame < 600; frame++)
            {
                target.rotation = Quaternion.Euler(80f * Mathf.Sin(frame * 0.05f), frame * 5f, 40f * Mathf.Sin(frame * 0.1f));
                Follow(FlightModel.Hover);

                heading = Vector3.Slerp(
                    heading, target.forward, 1f - Mathf.Exp(-Tuning.Camera.FollowResponse * FrameSeconds)).normalized;
                var position = target.position - heading * Tuning.Camera.Distance + Vector3.up * Tuning.Camera.Height;
                var lookAt = target.position + heading * Tuning.Camera.LookAhead;
                Assert.That(Vector3.Distance(follow.transform.position, position), Is.LessThan(0.001f));
                Assert.That(Quaternion.Dot(follow.transform.rotation, Quaternion.LookRotation(lookAt - position, Vector3.up)),
                    Is.EqualTo(1f).Within(1e-5f).Or.EqualTo(-1f).Within(1e-5f));
            }
        }

        [Test]
        public void ViewLoopsWithoutAFlip(
            [Values(90f, 200f, 315f)] float degreesPerSecond, [Values(0f, 0.5f, 5f)] float offTheVertical,
            [Values(0f, 720f)] float rollPerSecond)
        {
            for (var frame = 0; frame < 480; frame++)
            {
                var before = follow.transform.rotation;
                target.rotation = Quaternion.Euler(0f, 0f, offTheVertical)
                    * Quaternion.Euler(-degreesPerSecond * FrameSeconds * frame, 0f, 0f)
                    * Quaternion.Euler(0f, 0f, rollPerSecond * FrameSeconds * frame);
                Follow(FlightModel.Rocket);
                // The view may turn as fast as the nose, and a little more while the horizon becomes level.
                Assert.That(Quaternion.Angle(before, follow.transform.rotation),
                    Is.LessThan(degreesPerSecond * FrameSeconds * 1.6f + 4f), $"Frame {frame}.");
            }
        }

        [Test]
        public void ViewDoesNotCopyTheRoll()
        {
            for (var frame = 0; frame < 120; frame++)
            {
                target.rotation = Quaternion.Euler(0f, 0f, frame * 7f);
                Follow(FlightModel.Rocket);
                Assert.That(follow.transform.right.y, Is.EqualTo(0f).Within(0.001f));
            }
        }

        /// <summary>The Ship turns once around itself, and the player keeps seeing where it goes.</summary>
        [Test]
        public void ViewStaysStillDuringAFlip([Values(-1f, 0f, 1f)] float side, [Values(-1f, 1f)] float front)
        {
            using var world = new FlightWorld(model: FlightModel.Rocket);
            world.Throw(Vector3.zero, Quaternion.identity, Vector3.forward * 80f);
            var view = follow.transform.rotation;
            world.Step(new ShipInput(default, stick: new System.Numerics.Vector2(side, side == 0f ? front : 0f), flip: true));
            var turned = 0f;
            for (var frame = 0; frame < 60; frame++)
            {
                world.Run(ShipInput.None, FrameSeconds);
                target.rotation = world.Ship.Rotation;
                turned = Mathf.Max(turned, Quaternion.Angle(target.rotation, Quaternion.identity));
                follow.Follow(target, Tuning, FrameSeconds, dashing: false, world.Ship.Velocity, FlightModel.Rocket,
                    flipping: world.Simulation.IsFlipping(0));
                Assert.That(Quaternion.Angle(view, follow.transform.rotation), Is.LessThan(1.5f), $"Frame {frame}.");
            }
            Assert.That(turned, Is.GreaterThan(170f));
        }

        [Test]
        public void ViewStaysAsItIsInAFlipThatStartsUpsideDown()
        {
            for (var frame = 0; frame <= 36; frame++)
            {
                target.rotation = Quaternion.Euler(-5f * frame, 0f, 0f);
                Follow(FlightModel.Rocket);
            }
            var view = follow.transform.rotation;
            Assert.That(follow.transform.up.y, Is.LessThan(-0.7f), "It did not stay with the loop.");
            for (var frame = 0; frame < 36; frame++)
            {
                target.rotation = Quaternion.Euler(180f + 10f * frame, 0f, 0f);
                follow.Follow(target, Tuning, FrameSeconds, false, model: FlightModel.Rocket, flipping: true);
                Assert.That(Quaternion.Angle(view, follow.transform.rotation), Is.LessThan(0.1f), $"Frame {frame}.");
            }
        }

        [Test]
        public void HorizonBecomesLevelAgainAfterHalfALoop([Values] FlightModel after)
        {
            for (var frame = 0; frame <= 36; frame++)
            {
                target.rotation = Quaternion.Euler(-5f * frame, 0f, 0f);
                Follow(FlightModel.Rocket);
            }
            Assert.That(follow.transform.up.y, Is.LessThan(-0.7f), "It did not stay with the loop.");
            for (var frame = 0; frame < 180; frame++)
            {
                var before = follow.transform.rotation;
                Follow(after);
                Assert.That(Quaternion.Angle(before, follow.transform.rotation), Is.LessThan(16f));
            }
            Assert.That(follow.transform.up.y, Is.GreaterThan(0.9f));
            Assert.That(follow.transform.right.y, Is.EqualTo(0f).Within(0.02f));
            Assert.That(follow.transform.forward.z, Is.LessThan(-0.9f), "It does not look along the nose.");
        }

        [Test]
        public void ViewStaysSmoothWhenTheModelChangesUpsideDown(
            [Values(FlightModel.Hover, FlightModel.SixAxis, FlightModel.GripDrift)] FlightModel to,
            [Values(-60f, 0f, 60f)] float noseUp)
        {
            using var world = new FlightWorld(model: FlightModel.Rocket);
            // The camera arrives here at the end of half a loop, so its picture is upside down too.
            for (var frame = 0; frame <= 60; frame++)
            {
                target.rotation = Quaternion.Euler(-(180f + noseUp) * frame / 60f, 0f, 0f);
                Follow(FlightModel.Rocket);
            }
            world.Throw(Vector3.zero, target.rotation, Vector3.zero);
            world.SwitchTo(to);
            var fastest = 0f;
            for (var frame = 0; frame < 120; frame++)
            {
                var before = follow.transform.rotation;
                world.Run(ShipInput.None, FrameSeconds);
                target.rotation = world.Ship.Rotation;
                Follow(to, world.Ship.Velocity);
                fastest = Mathf.Max(fastest, Quaternion.Angle(before, follow.transform.rotation));
            }
            TestContext.WriteLine($"Fastest: {fastest} degrees in a frame.");
            Assert.That(fastest, Is.LessThan(16f));
            Assert.That(follow.transform.right.y, Is.EqualTo(0f).Within(0.02f));
            Assert.That(follow.transform.up.y, Is.GreaterThan(0f));
        }

        [Test]
        public void ViewLooksBetweenTheNoseAndTheMovementInGripDrift()
        {
            Follow(FlightModel.GripDrift, new Vector3(60f, 0f, 0f), 2f);
            Assert.That(Heading(), Is.EqualTo(45f).Within(1f));
            Follow(FlightModel.GripDrift, Vector3.zero, 2f);
            Assert.That(Heading(), Is.EqualTo(0f).Within(1f));
            // Straight backwards there is no side to look to.
            Follow(FlightModel.GripDrift, new Vector3(0.1f, 0f, -60f), 2f);
            Assert.That(Heading(), Is.EqualTo(0f).Within(1f));
            Follow(FlightModel.SixAxis, new Vector3(60f, 0f, 0f), 2f);
            Assert.That(Heading(), Is.EqualTo(0f).Within(1f));
        }

        /// <summary>Seen from a drift, the way there from a steep nose must not lead over the top.</summary>
        [Test]
        public void ViewStaysLevelWhenADriftingShipLooksUpOrDown(
            [Values(-1f, 1f)] float pitch, [Values(60f, 120f, 150f, 175f)] float driftAngle, [Values(75f, 25f)] float speed)
        {
            using var world = new FlightWorld(model: FlightModel.GripDrift);
            world.Throw(Vector3.zero, Quaternion.identity, Quaternion.Euler(0f, driftAngle, 0f) * Vector3.forward * speed);
            Follow(FlightModel.GripDrift, world.Ship.Velocity, 2f);
            FlyLevel(world, new ShipInput(default, 0f, pitch, leftTrigger: 0.4f), 1.5f);
        }

        [Test]
        public void ViewStaysLevelInAFall(
            [ValueSource(nameof(Falls))] Vector3 velocity, [Values(-80f, -60f, 0f, 60f)] float noseUp,
            [Values(-1f, 0f, 1f)] float pitch)
        {
            using var world = new FlightWorld(model: FlightModel.GripDrift);
            world.Step(new ShipInput(default, toggleEngines: true));
            world.Throw(Vector3.zero, Quaternion.Euler(-noseUp, 0f, 0f), velocity);
            target.rotation = world.Ship.Rotation;
            Follow(FlightModel.GripDrift, velocity, 2f);
            FlyLevel(world, new ShipInput(default, 0f, pitch), 1.5f);
        }

        [Test]
        public void ViewStaysLevelAtTheHighestPitchThatTuningAllows(
            [Values(FlightModel.Hover, FlightModel.SixAxis, FlightModel.GripDrift)] FlightModel model,
            [Values(-1f, 1f)] float pitch)
        {
            const float highest = 85f;
            using var world = new FlightWorld(model: model, tuning: FlightWorld.TuningWith(tuning =>
                tuning.Flight.MaxPitch = tuning.SixAxis.MaxPitch = tuning.GripDrift.MaxPitch = highest));
            FlyLevel(world, new ShipInput(new System.Numerics.Vector3(0f, 0f, 1f), 0.7f, pitch), 3f, model);
        }

        /// <summary>Mostly falls that go a little backwards, where the side to look to changes fastest.</summary>
        [Test]
        public void ViewStaysLevelAndCalmInAnyGripDriftFlight([NUnit.Framework.Range(1, 10)] int seed)
        {
            var random = new System.Random(seed);
            float Between(float least, float most) => Mathf.Lerp(least, most, (float)random.NextDouble());
            using var world = new FlightWorld(model: FlightModel.GripDrift);
            for (var flight = 0; flight < 10; flight++)
            {
                world.Throw(Vector3.zero, Quaternion.Euler(Between(-80f, 80f), 0f, 0f),
                    new Vector3(Between(-10f, 10f), Between(-90f, 20f), Between(-30f, 10f)));
                target.rotation = world.Ship.Rotation;
                follow.Snap(target, Tuning.Camera);
                Follow(FlightModel.GripDrift, world.Ship.Velocity, 2f);
                for (var part = 0; part < 4; part++)
                {
                    world.Step(new ShipInput(default, toggleEngines: random.Next(2) == 0));
                    FlyLevel(world, new ShipInput(default, 0f, Between(-1.5f, 1.5f), rightTrigger: Between(-1f, 1f),
                        leftTrigger: Between(-1f, 0.5f)), 0.4f);
                }
            }
        }

        private static IEnumerable<Vector3> Falls()
        {
            yield return new Vector3(0f, -60f, -20f);
            yield return new Vector3(3f, -60f, -20f);
            yield return new Vector3(0.5f, -60f, -3f);
            yield return new Vector3(3f, -60f, 0.5f);
            yield return new Vector3(0.1f, -90f, -40f);
        }

        /// <summary>Lets the camera follow a flight and checks each picture.</summary>
        private void FlyLevel(
            FlightWorld world, ShipInput input, float seconds, FlightModel model = FlightModel.GripDrift)
        {
            var fastest = 0f;
            var fastestShip = 0f;
            for (var frame = 0; frame < seconds / FrameSeconds; frame++)
            {
                var right = follow.transform.right;
                var nose = Vector3.ProjectOnPlane(target.forward, Vector3.up);
                world.Run(input, FrameSeconds);
                target.rotation = world.Ship.Rotation;
                Follow(model, world.Ship.Velocity);
                Assert.That(follow.transform.right.y, Is.EqualTo(0f).Within(0.01f), $"Frame {frame} is tilted.");
                Assert.That(follow.transform.up.y, Is.GreaterThan(0f), $"Frame {frame} is upside down.");
                fastestShip = Mathf.Max(fastestShip, Vector3.Angle(
                    nose, Vector3.ProjectOnPlane(target.forward, Vector3.up)) / FrameSeconds);
                fastest = Mathf.Max(fastest, Vector3.Angle(right, follow.transform.right) / FrameSeconds);
            }
            TestContext.WriteLine($"Fastest: {fastest} degrees per second, Ship {fastestShip}.");
            Assert.That(fastest, Is.LessThan(fastestShip + 150f), "The view turns round by itself.");
        }

        private float Heading() =>
            Vector3.SignedAngle(Vector3.forward, Vector3.ProjectOnPlane(follow.transform.forward, Vector3.up), Vector3.up);

        private void Follow(FlightModel model, Vector3 velocity = default, float seconds = FrameSeconds) =>
            follow.Follow(target, Tuning, seconds, dashing: false, velocity, model);
    }
}
