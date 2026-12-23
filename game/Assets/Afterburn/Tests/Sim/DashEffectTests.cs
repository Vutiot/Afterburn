using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;

namespace Afterburn.Sim.Tests
{
    public sealed class DashEffectTests
    {
        private static GameTuningData Tuning => FlightWorld.Tuning;

        [Test]
        public void EffectsLastTheTunedTimeAfterADash()
        {
            using var world = new FlightWorld();
            Assert.That(HasJustDashed(world), Is.False);
            world.Step(new ShipInput(default, dash: true));
            Assert.That(HasJustDashed(world), Is.True);
            world.Run(ShipInput.None, Tuning.DashEffect.Seconds * 0.9f);
            Assert.That(HasJustDashed(world), Is.True);
            world.Run(ShipInput.None, Tuning.DashEffect.Seconds * 0.2f);
            Assert.That(HasJustDashed(world), Is.False);
        }

        [Test]
        public void EveryFlameLeavesATrailWhileDashing(
            [Values("Client/Ship3Orange.prefab", "Client/Ship3Blue.prefab")] string prefab)
        {
            var view = Object.Instantiate(FlightWorld.Load<GameObject>(prefab)).GetComponent<ShipView>();
            try
            {
                using var world = new FlightWorld();
                view.Place(world.Ship);
                foreach (var dashing in new[] { false, true, true, false })
                {
                    view.ShowDash(dashing, Tuning.DashEffect);
                    var trails = view.GetComponentsInChildren<TrailRenderer>();
                    Assert.That(trails.Length, Is.EqualTo(4));
                    Assert.That(trails, Has.All.Property("emitting").EqualTo(dashing));
                    Assert.That(trails, Has.All.Property("sharedMaterial").Not.Null);
                }
            }
            finally
            {
                Object.DestroyImmediate(view.gameObject);
            }
        }

        [Test]
        public void ViewWidensDuringADashAndGoesBack()
        {
            var camera = new GameObject("Camera", typeof(Camera), typeof(FollowCamera)).GetComponent<Camera>();
            var target = new GameObject("Target").transform;
            try
            {
                var follow = camera.GetComponent<FollowCamera>();
                var normal = Tuning.Camera.FieldOfView;
                follow.Snap(target, Tuning.Camera);
                Assert.That(camera.fieldOfView, Is.EqualTo(normal).Within(0.01f));
                follow.Follow(target, Tuning, 0.2f, dashing: true);
                Assert.That(camera.fieldOfView, Is.GreaterThan(normal + Tuning.DashEffect.FieldOfView * 0.5f));
                follow.Follow(target, Tuning, 2f, dashing: false);
                Assert.That(camera.fieldOfView, Is.EqualTo(normal).Within(0.01f));
            }
            finally
            {
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(target.gameObject);
            }
        }

        private static bool HasJustDashed(FlightWorld world) =>
            SoloFlight.HasJustDashed(world.Simulation.DashSecondsLeft(0), Tuning);
    }
}
