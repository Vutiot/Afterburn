using System;
using System.Linq;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Afterburn.Sim.Tests
{
    public sealed class FlightComparisonTests
    {
        private static GameTuningData Tuning => FlightWorld.Tuning;

        [TestCase(true, 200f, "Plafond 200 m/s : ON")]
        [TestCase(false, 200f, "Plafond 200 m/s : OFF")]
        [TestCase(true, 150f, "Plafond 150 m/s : ON")]
        [TestCase(true, 0f, "Plafond : aucun")]
        [TestCase(false, 0f, "Plafond : aucun")]
        public void ButtonTellsTheStateOfTheSpeedLimit(bool on, float limit, string expected) =>
            Assert.That(FlightComparison.DescribeSpeedLimit(on, limit), Is.EqualTo(expected));

        [Test]
        public void SpeedIsShownInWholeMetresPerSecond() =>
            Assert.That(FlightComparison.DescribeSpeed(79.6f, 198.3f), Is.EqualTo("Vitesse 80 m/s     Max 198 m/s"));

        [Test]
        public void EveryModelHasItsOwnNameAndControls([Values] FlightModel model)
        {
            var others = Enum.GetValues(typeof(FlightModel)).Cast<FlightModel>().Where(other => other != model);
            Assert.That(others.Select(FlightModelLook.Name), Has.None.EqualTo(FlightModelLook.Name(model)));
            Assert.That(FlightModelLook.Hint(model), Is.Not.Empty);
            foreach (var control in FlightModelLook.Controls(model))
            {
                Assert.That(control.Action, Is.Not.Empty);
                Assert.That(control.Gamepad, Is.Not.Empty);
                Assert.That(control.Keyboard, Is.Not.Empty);
            }
        }

        [TestCase(1920f, 1080f)]
        [TestCase(1280f, 960f)]
        public void ButtonsFitSideBySideAtTheTop(float width, float height)
        {
            var (model, speedLimit) = FlightComparison.Buttons(new Vector2(width, height), Tuning.Display);
            Assert.That(model.xMin, Is.GreaterThan(0f));
            Assert.That(speedLimit.xMin, Is.GreaterThan(model.xMax));
            Assert.That(speedLimit.xMax, Is.LessThan(width));
            Assert.That(model.yMin, Is.GreaterThan(height * 0.9f));
            Assert.That(model.yMax, Is.LessThan(height));
        }

        [Test]
        public void ControlsShowAtTheStartAndAfterEachSwitchOfTheModel()
        {
            WithComparison(comparison =>
            {
                Record(comparison, FlightModel.Hover, true, 0f);
                AssertShownFor(comparison, Tuning.Display.ControlsSeconds);
                Record(comparison, FlightModel.Hover, false, 0f);
                Assert.That(comparison.ShowsControls, Is.False);
                Record(comparison, FlightModel.SixAxis, false, 0f);
                AssertShownFor(comparison, Tuning.Display.ControlsSeconds);
            });
        }

        [Test]
        public void HighestSpeedStartsAgainWithEachSwitch()
        {
            WithComparison(comparison =>
            {
                Record(comparison, FlightModel.Hover, true, 80f);
                Record(comparison, FlightModel.Hover, true, 200f);
                Record(comparison, FlightModel.Hover, true, 90f);
                Assert.That(comparison.HighestSpeed, Is.EqualTo(200f));
                Record(comparison, FlightModel.Hover, false, 85f);
                Assert.That(comparison.HighestSpeed, Is.EqualTo(85f));
                Record(comparison, FlightModel.Hover, false, 300f);
                Record(comparison, FlightModel.SixAxis, false, 70f);
                Assert.That(comparison.HighestSpeed, Is.EqualTo(70f));
            });
        }

        [Test]
        public void MarkerShowsWhereTheShipGoes()
        {
            var view = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>();
            try
            {
                view.aspect = 16f / 9f;
                view.transform.position = new Vector3(0f, 0f, -11f);
                Assert.That(Marker(view, Vector3.forward * 1f), Is.Null, "It hardly moves.");
                Assert.That(Vector2.Distance(Marker(view, Vector3.forward * 80f).Value, Vector2.one / 2f), Is.LessThan(0.001f));
                Assert.That(Marker(view, new Vector3(20f, 0f, 80f)).Value.x, Is.InRange(0.55f, 0.75f));
                Assert.That(Marker(view, new Vector3(0f, -20f, 80f)).Value.y, Is.InRange(0.2f, 0.45f));
                // Outside the picture and behind the camera, it stays at the edge.
                Assert.That(Marker(view, new Vector3(-80f, 0f, 0f)).Value.x, Is.EqualTo(0.03f).Within(0.01f));
                Assert.That(Marker(view, new Vector3(80f, 0f, -80f)).Value.x, Is.EqualTo(0.97f).Within(0.01f));
            }
            finally
            {
                Object.DestroyImmediate(view.gameObject);
            }
        }

        private static Vector2? Marker(Camera view, Vector3 velocity) =>
            TravelMarker.Place(view, Vector3.zero, velocity, Tuning.Display);

        private static void Record(FlightComparison comparison, FlightModel model, bool speedLimitOn, float speed)
        {
            comparison.Record(model, speedLimitOn, speed, Tuning.Display);
            comparison.Show(Tuning, 0f);
        }

        private static void AssertShownFor(FlightComparison comparison, float seconds)
        {
            Assert.That(comparison.ShowsControls, Is.True);
            comparison.Show(Tuning, seconds * 0.9f);
            Assert.That(comparison.ShowsControls, Is.True);
            comparison.Show(Tuning, seconds * 0.2f);
            Assert.That(comparison.ShowsControls, Is.False);
        }

        private static void WithComparison(Action<FlightComparison> test)
        {
            var comparison = new GameObject("Comparison").AddComponent<FlightComparison>();
            try
            {
                test(comparison);
            }
            finally
            {
                Object.DestroyImmediate(comparison.gameObject);
            }
        }
    }
}
