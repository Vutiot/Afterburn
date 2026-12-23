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

        private float Heading() =>
            Vector3.SignedAngle(Vector3.forward, Vector3.ProjectOnPlane(follow.transform.forward, Vector3.up), Vector3.up);

        private void Follow(FlightModel model, Vector3 velocity = default, float seconds = FrameSeconds) =>
            follow.Follow(target, Tuning, seconds, dashing: false, velocity, model);
    }
}
