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

        private void Fly(FlightWorld world, ShipInput input, float seconds)
        {
            for (var time = 0f; time < seconds; time += FrameSeconds)
            {
                world.Run(input, FrameSeconds, () => view.Record(world.Ship));
                view.UpdateLean(FlightWorld.Tuning, FrameSeconds);
                view.Show(1f);
            }
        }
    }
}
