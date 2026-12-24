using System.Linq;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    [TestFixture("Client/ShipView.prefab")]
    [TestFixture("Client/Ship3Orange.prefab")]
    [TestFixture("Client/Ship3Blue.prefab")]
    public sealed class ShipViewTests
    {
        private const float FrameSeconds = 1f / 60f;
        private readonly string prefab;
        private ShipView view;

        public ShipViewTests(string prefab) => this.prefab = prefab;

        [SetUp]
        public void CreateView() => view = Object.Instantiate(FlightWorld.Load<GameObject>(prefab)).GetComponent<ShipView>();

        [TearDown]
        public void DestroyView() => Object.DestroyImmediate(view.gameObject);

        [Test]
        public void ShipLeansIntoATurn([Values(-1f, 1f)] float side) =>
            AssertLeans(new ShipInput(new Numerics.Vector3(0f, 0f, 1f), side), side);

        [Test]
        public void ShipLeansIntoAStrafe([Values(-1f, 1f)] float side) =>
            AssertLeans(new ShipInput(new Numerics.Vector3(side, 0f, 0f)), side);

        [Test]
        public void EnginesGlowOnlyWhileTheyAreOn()
        {
            var glow = view.GetComponentsInChildren<Transform>().Single(part => part.name == "Engine Glow").gameObject;
            using var world = new FlightWorld();
            view.Place(world.Ship);
            Assert.That(glow.activeInHierarchy, Is.True);
            world.Step(new ShipInput(default, toggleEngines: true));
            view.Record(world.Ship);
            Assert.That(glow.activeInHierarchy, Is.False);
        }

        [Test]
        public void NozzlesAreDarkWithTheEnginesCut()
        {
            // Only the ship 3 models have nozzles that are part of the hull.
            var nozzles = view.GetComponentsInChildren<MeshRenderer>()
                .SelectMany(part => part.sharedMaterials.Select((material, slot) => (part, material, slot)))
                .Where(found => found.material.name.EndsWith("Fire")).ToArray();
            Assert.That(nozzles.Length, Is.EqualTo(prefab.Contains("Ship3") ? 1 : 0));

            using var world = new FlightWorld();
            view.Place(world.Ship);
            foreach (var enginesOn in new[] { true, false, false, true })
            {
                if (world.Ship.EnginesOn != enginesOn)
                    world.Step(new ShipInput(default, toggleEngines: true));
                view.Record(world.Ship);
                foreach (var (part, material, slot) in nozzles)
                {
                    var changes = new MaterialPropertyBlock();
                    part.GetPropertyBlock(changes, slot);
                    Assert.That(changes.isEmpty, Is.EqualTo(enginesOn));
                    Assert.That(changes.GetColor("_EmissionColor").maxColorComponent, Is.EqualTo(0f));
                    Assert.That(material.GetColor("_EmissionColor").maxColorComponent, Is.GreaterThan(1f), "It is shared.");
                }
            }
        }

        [Test]
        public void FlamesGrowBackwardsWithThrustAndBurstInADash()
        {
            var tuning = FlightWorld.Tuning.Flames;
            using var world = new FlightWorld();
            view.Place(world.Ship);
            view.ShowFlames(false, tuning, 10f);
            var idle = Flames();
            world.Step(new ShipInput(new Numerics.Vector3(0f, 0f, 1f)));
            view.Record(world.Ship);
            view.ShowFlames(false, tuning, 10f);
            var thrusting = Flames();
            view.ShowFlames(true, tuning, 10f);
            var dashing = Flames();

            Assert.That(idle.size.z, Is.EqualTo(tuning.IdleLength).Within(0.01f));
            Assert.That(thrusting.size.z, Is.EqualTo(tuning.ThrustLength).Within(0.01f));
            Assert.That(dashing.size.z, Is.EqualTo(tuning.DashLength).Within(0.01f));
            Assert.That(thrusting.max.z, Is.EqualTo(idle.max.z).Within(0.01f), "The flame left its nozzle.");
            Assert.That(dashing.max.z, Is.EqualTo(idle.max.z).Within(0.01f), "The flame left its nozzle.");
        }

        [TestCase(FlightModel.SixAxis, 25f, 46f)]
        [TestCase(FlightModel.Rocket, 0f, 0.1f)]
        [TestCase(FlightModel.GripDrift, 50f, 61f)]
        public void EveryModelLeansItsOwnWayIntoATurn(FlightModel model, float least, float most)
        {
            using var world = new FlightWorld(model: model);
            view.Place(world.Ship);
            Fly(world, new ShipInput(new Numerics.Vector3(0f, 0f, 1f), 1f), 0.6f, model);
            var lean = Vector3.Angle(view.transform.up, world.Ship.Rotation * Vector3.up);
            Assert.That(lean, Is.InRange(least, most));
        }

        /// <summary>A lean that is not a number would stay so for the whole flight.</summary>
        [Test]
        public void ShipThatCannotTurnDoesNotLean([Values] FlightModel model)
        {
            var tuning = FlightWorld.TuningWith(values => values.Flight.YawSpeed = values.SixAxis.YawSpeed
                = values.Rocket.YawAcceleration = values.GripDrift.YawSpeed = 0f);
            Assert.That(FlightModelLook.Lean(model, 0f, 0f, 80f, tuning), Is.EqualTo(0f));
            Assert.That(FlightModelLook.Lean(model, 90f, 0f, 80f, tuning), Is.EqualTo(0f));
        }

        private Bounds Flames()
        {
            var flames = view.GetComponentsInChildren<MeshRenderer>().Where(part => part.name.EndsWith("Flame")).ToArray();
            // The placeholder and ship 3 have different numbers of them, all at the same place along the hull.
            var bounds = flames[0].bounds;
            foreach (var flame in flames)
                bounds.Encapsulate(flame.bounds);
            return bounds;
        }

        private void AssertLeans(ShipInput input, float side)
        {
            using var world = new FlightWorld();
            view.Place(world.Ship);
            Fly(world, input, 0.5f);

            var lean = Vector3.Angle(view.transform.up, world.Ship.Rotation * Vector3.up);
            Assert.That(lean, Is.InRange(25f, 46f));
            // The wing on the inside of the turn points down.
            Assert.That(view.transform.right.y * side, Is.LessThan(0f));
            // The camera follows this direction, so it must be the Ship's own.
            Assert.That(Vector3.Angle(view.transform.forward, world.Ship.Rotation * Vector3.forward), Is.LessThan(0.1f));

            Fly(world, ShipInput.None, 1f);
            Assert.That(Vector3.Angle(view.transform.up, Vector3.up), Is.LessThan(1f));
        }

        private void Fly(
            FlightWorld world, ShipInput input, float seconds, FlightModel model = FlightModel.Hover)
        {
            for (var time = 0f; time < seconds; time += FrameSeconds)
            {
                world.Run(input, FrameSeconds, () => view.Record(world.Ship));
                view.UpdateLean(FlightWorld.Tuning, FrameSeconds, model);
                view.Show(1f);
            }
        }
    }
}
