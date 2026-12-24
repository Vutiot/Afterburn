using System.Collections.Generic;
using System.Linq;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    /// <summary>The state in a real flight, and what a player sees of it.</summary>
    public sealed class SupersonicFlightTests
    {
        private static readonly ShipInput Push = new ShipInput(new Numerics.Vector3(0f, 0f, 1f));
        private static readonly ShipInput Dash = new ShipInput(new Numerics.Vector3(0f, 0f, 1f), dash: true);

        private static GameTuningData Tuning => FlightWorld.Tuning;

        private static IEnumerable<FlightModel> Models => FlightModels.Offered;

        [Test]
        public void OnlyADashMakesAShipSupersonicAndPushingKeepsItSo([ValueSource(nameof(Models))] FlightModel model)
        {
            using var world = new FlightWorld(model: model);
            world.Run(Push, 3f, AssertSlow);
            // A dive with the Engines cut is fast, but none of its speed is left for the next one.
            for (var dive = 0; dive < 6; dive++)
            {
                world.Step(new ShipInput(default, toggleEngines: true));
                world.Run(ShipInput.None, 2f, AssertSlow);
                world.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), toggleEngines: true));
                world.Run(Push, 1f, AssertSlow);
                Assert.That(world.Ship.Velocity.magnitude,
                    Is.LessThan(FlightModels.Of(model).Tuning(Tuning).MaxSpeed + 1f), $"Dive {dive}.");
            }
            world.Step(Dash);
            Assert.That(world.Simulation.IsSupersonic(0), Is.True, "It shows in the tick of the Dash.");
            world.Run(Push, 5f, () => Assert.That(world.Simulation.IsSupersonic(0), Is.True));

            void AssertSlow() => Assert.That(world.Simulation.IsSupersonic(0), Is.False);
        }

        [Test]
        public void LettingGoEndsItBeforeTheShipIsBackAtItsMaximumSpeed([ValueSource(nameof(Models))] FlightModel model)
        {
            using var world = new FlightWorld(model: model);
            world.Run(Push, 2f);
            world.Step(Dash);
            world.Run(ShipInput.None, 0.5f);
            Assert.That(world.Simulation.IsSupersonic(0), Is.True);
            world.Run(ShipInput.None, 0.3f);
            Assert.That(world.Simulation.IsSupersonic(0), Is.False);
            Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(120f));
        }

        [Test]
        public void WallEndsItAtOnce()
        {
            using var world = new FlightWorld(inTestRoom: true, model: FlightModels.Reference);
            world.Run(Push, 0.5f);
            world.Step(Dash);
            var speed = 0f;
            for (var ticks = FlightWorld.Ticks(5f); ticks > 0 && world.Simulation.IsSupersonic(0); ticks--)
            {
                speed = world.Ship.Velocity.magnitude;
                world.Step(Push);
            }
            Assert.That(world.Simulation.IsSupersonic(0), Is.False);
            Assert.That(speed, Is.GreaterThan(Tuning.Supersonic.From), "It was over before the wall.");
        }

        [Test]
        public void SameInputsKeepTheSameSpeedAndState([ValueSource(nameof(Models))] FlightModel model)
        {
            Assert.That(Flight(), Is.EqualTo(Flight()));

            (Vector3, Quaternion, bool)[] Flight()
            {
                using var world = new FlightWorld(inTestRoom: true, model: model);
                return Enumerable.Range(0, FlightWorld.Ticks(12f)).Select(tick =>
                {
                    var steering = Mathf.Sin(tick / 150f) * 0.2f;
                    var push = tick % 700 < 600 ? 1f : 0f;
                    world.Step(new ShipInput(new Numerics.Vector3(0f, 0f, push), steering, dash: tick % 300 == 60));
                    return (world.Ship.Velocity, world.Ship.Rotation, world.Simulation.IsSupersonic(0));
                }).ToArray();
            }
        }

        [Test]
        public void ItChangesNothingInTheFlight([ValueSource(nameof(Models))] FlightModel model)
        {
            using var world = new FlightWorld(model: model);
            using var never = new FlightWorld(model: model, tuning: FlightWorld.TuningWith(tuning =>
                tuning.Supersonic.From = tuning.Supersonic.Until = 10000f));
            var supersonicTicks = 0;
            for (var tick = 0; tick < FlightWorld.Ticks(10f); tick++)
            {
                foreach (var each in new[] { world, never })
                    each.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), Mathf.Sin(tick / 200f) * 0.3f, dash: true));
                Assert.That(world.Ship.Velocity, Is.EqualTo(never.Ship.Velocity));
                Assert.That(never.Simulation.IsSupersonic(0), Is.False);
                supersonicTicks += world.Simulation.IsSupersonic(0) ? 1 : 0;
            }
            Assert.That(supersonicTicks, Is.GreaterThan(FlightWorld.Ticks(3f)));
        }

        [TestCase("Client/Ship3Orange.prefab", 4)]
        [TestCase("Client/Ship3Blue.prefab", 4)]
        // The placeholder has no wing tips set up.
        [TestCase("Client/ShipView.prefab", 0)]
        public void EveryWingTipLeavesATrailOfItsOwnColour(string prefab, int expected)
        {
            var view = Object.Instantiate(FlightWorld.Load<GameObject>(prefab)).GetComponent<ShipView>();
            try
            {
                using var world = new FlightWorld();
                view.Place(world.Ship);
                foreach (var supersonic in new[] { false, true, true, false })
                {
                    view.ShowSupersonic(supersonic, Tuning.SupersonicEffect);
                    var trails = view.GetComponentsInChildren<TrailRenderer>();
                    Assert.That(trails.Length, Is.EqualTo(expected));
                    Assert.That(trails, Has.All.Property("emitting").EqualTo(supersonic));
                    Assert.That(trails, Has.All.Property("sharedMaterial").Not.Null);
                    // Unity keeps the colours of a trail in whole steps of 1 in 255.
                    Assert.That(trails.Select(trail => (Color32)trail.startColor),
                        Has.All.EqualTo((Color32)ScreenDrawing.Supersonic));
                }
                var places = view.GetComponentsInChildren<TrailRenderer>().Select(trail => trail.transform.position).ToArray();
                Assert.That(places, Is.Unique);
                Assert.That(places.Select(place => Mathf.Abs(place.x)), Has.All.EqualTo(1.69f).Within(0.05f));
            }
            finally
            {
                Object.DestroyImmediate(view.gameObject);
            }
        }

        [Test]
        public void ViewStaysALittleWiderAndGoesBack()
        {
            var camera = new GameObject("Camera", typeof(Camera), typeof(FollowCamera)).GetComponent<Camera>();
            var target = new GameObject("Target").transform;
            try
            {
                var follow = camera.GetComponent<FollowCamera>();
                var (normal, wider) = (Tuning.Camera.FieldOfView, Tuning.SupersonicEffect.FieldOfView);
                follow.Snap(target, Tuning.Camera);
                follow.Follow(target, Tuning, 2f, dashing: true, supersonic: true);
                Assert.That(camera.fieldOfView, Is.EqualTo(normal + Tuning.DashEffect.FieldOfView).Within(0.01f));
                follow.Follow(target, Tuning, 2f, dashing: false, supersonic: true);
                Assert.That(camera.fieldOfView, Is.EqualTo(normal + wider).Within(0.01f));
                Assert.That(wider, Is.LessThan(Tuning.DashEffect.FieldOfView));
                follow.Follow(target, Tuning, 2f, dashing: false);
                Assert.That(camera.fieldOfView, Is.EqualTo(normal).Within(0.01f));
            }
            finally
            {
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(target.gameObject);
            }
        }

        [Test]
        public void ScreenTellsItInAColourOfItsOwn()
        {
            var screen = new Vector2(1920f, 1080f);
            var usual = FlightStatus.Draw(screen, true, 0f, false, false, Tuning.Display);
            var drawing = FlightStatus.Draw(screen, true, 0f, false, true, Tuning.Display);
            Assert.That(usual.Texts.Select(text => text.Words), Has.None.EqualTo("SUPERSONIC"));
            Assert.That(drawing.Texts.Last().Words, Is.EqualTo("SUPERSONIC"));
            Assert.That(drawing.Boxes.Last().color, Is.EqualTo(ScreenDrawing.Supersonic));
            Assert.That(drawing.Boxes.Take(3), Is.EqualTo(usual.Boxes), "Nothing else moves.");
        }
    }
}
