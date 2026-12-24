using System;
using System.Linq;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;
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
            Assert.That(others.Select(FlightModelLook.Subtitle), Has.None.EqualTo(FlightModelLook.Subtitle(model)));
            Assert.That(FlightModelLook.Subtitle(model), Is.Not.Empty);
            foreach (var control in FlightModelLook.Controls(model))
            {
                Assert.That(control.Action, Is.Not.Empty);
                Assert.That(control.Gamepad, Is.Not.Empty);
                Assert.That(control.Keyboard, Is.Not.Empty);
            }
        }

        [TestCase(FlightModel.Hover, "1 Actuel", "MODE 1 : ACTUEL")]
        [TestCase(FlightModel.SixAxis, "2 Six-Axis", "MODE 2 : SIX-AXIS")]
        [TestCase(FlightModel.Rocket, "3 Rocket", "MODE 3 : ROCKET")]
        [TestCase(FlightModel.GripDrift, "4 Grip + Drift", "MODE 4 : GRIP + DRIFT")]
        public void ModelsAreNumberedInTheTabsAndInTheTitle(FlightModel model, string tab, string title)
        {
            Assert.That(FlightModelLook.TabName(model), Is.EqualTo(tab));
            Assert.That(FlightModelLook.Title(model), Is.EqualTo(title));
        }

        [Test]
        public void ClicksAreMeasuredFromTheBottomOfWhatIsDrawn()
        {
            WithComparison(comparison =>
            {
                Assert.That(comparison.ModelTabs, Is.Empty, "Nothing is drawn yet.");
                Record(comparison, FlightModel.Rocket, true, 80f);
                var layout = new FlightComparisonLayout(
                    new Vector2(Screen.width, Screen.height), Tuning.Display, FlightModel.Rocket, true,
                    Tuning.SpeedLimit, true, false);
                for (var i = 0; i < layout.ModelTabs.Count; i++)
                    AssertSame(comparison.ModelTabs[i], layout.ModelTabs[i]);
                AssertSame(comparison.SpeedLimitButton, layout.SpeedLimitButton);
            });

            static void AssertSame(Rect fromBottom, Rect drawn)
            {
                Assert.That(Vector2.Distance(fromBottom.size, drawn.size), Is.LessThan(0.01f));
                Assert.That(fromBottom.center.x, Is.EqualTo(drawn.center.x).Within(0.01f));
                Assert.That(fromBottom.center.y, Is.EqualTo(Screen.height - drawn.center.y).Within(0.01f));
            }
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
        public void ControlsShownByThePlayerStayUntilHiddenOrTheNextModel()
        {
            WithComparison(comparison =>
            {
                Record(comparison, FlightModel.Hover, true, 0f);
                comparison.ToggleControls();
                Assert.That(comparison.ShowsControls, Is.False, "It hides the list that shows by itself.");
                comparison.ToggleControls();
                comparison.Show(Tuning, 1000f);
                Record(comparison, FlightModel.Hover, false, 0f);
                Assert.That(comparison.ShowsControls, Is.True);
                comparison.ToggleControls();
                Assert.That(comparison.ShowsControls, Is.False);

                comparison.ToggleControls();
                Record(comparison, FlightModel.Rocket, false, 0f);
                AssertShownFor(comparison, Tuning.Display.ControlsSeconds);
            });
        }

        [Test]
        public void DisplayFollowsEverythingItShows()
        {
            var tuning = FlightWorld.TuningWith(_ => { });
            var screen = new Vector2(1920f, 1080f);
            var (model, limitOn, speed, highest, list, captured) = (FlightModel.Hover, true, 0f, 0f, true, false);
            WithComparison(comparison =>
            {
                Check("the start");
                Check("the speed", () => speed = highest = 80f);
                Check("a lower speed", () => speed = 30f);
                Check("the flight model", () => (model, highest) = (FlightModel.Rocket, speed));
                Check("the speed limit", () => (limitOn, highest) = (false, speed));
                Check("the window", () => screen = new Vector2(600f, 800f));
                Check("the tuned text", () => tuning.Display.TextHeight *= 0.8f);
                Check("the tuned list", () => tuning.Display.ControlsTextHeight *= 0.8f);
                Check("the tuned speed limit", () => tuning.SpeedLimit = 150f);
                Check("the hidden list", () => { comparison.ToggleControls(); list = false; });
                Check("the captured mouse", () => captured = true);

                void Check(string what, Action change = null)
                {
                    change?.Invoke();
                    comparison.Record(model, limitOn, speed, tuning.Display);
                    comparison.Show(tuning, 0f, captured);
                    var fresh = new FlightComparisonLayout(
                        screen, tuning.Display, model, limitOn, tuning.SpeedLimit, list, captured);
                    fresh.ShowSpeed(speed, highest);
                    AssertSame(comparison.LayoutFor(screen).Drawing, fresh.Drawing, what);
                }
            });
        }

        [Test]
        public void StatusFollowsEverythingItShows()
        {
            var tuning = FlightWorld.TuningWith(_ => { }).Display;
            var screen = new Vector2(1920f, 1080f);
            var status = new GameObject("Status").AddComponent<FlightStatus>();
            try
            {
                Assert.That(status.DrawingFor(screen), Is.Null, "Nothing to show yet.");
                Check(true, 0f, null);
                Check(true, 1.94f, null);
                Check(true, 1.84f, null);
                Check(false, 1.84f, null);
                Check(false, 1.84f, false);
                Check(false, 1.84f, true);
                Check(false, 1.84f, true, supersonic: true);
                screen = new Vector2(600f, 800f);
                Check(false, 1.84f, true);
                tuning.TextHeight *= 0.8f;
                Check(false, 1.84f, true);
            }
            finally
            {
                Object.DestroyImmediate(status.gameObject);
            }

            void Check(bool enginesOn, float dashSecondsLeft, bool? drifting, bool supersonic = false)
            {
                status.Show(enginesOn, dashSecondsLeft, drifting, supersonic, tuning);
                AssertSame(status.DrawingFor(screen),
                    FlightStatus.Draw(screen, enginesOn, dashSecondsLeft, drifting, supersonic, tuning),
                    $"{enginesOn} {dashSecondsLeft} {supersonic}");
            }
        }

        [Test]
        public void FrameWithNothingNewLeavesNoGarbage()
        {
            var tuning = Tuning;
            var screen = new Vector2(1920f, 1080f);
            var status = new GameObject("Status").AddComponent<FlightStatus>();
            try
            {
                WithComparison(comparison =>
                {
                    // The second frame is the first that compares with the one before, which .NET prepares once.
                    Frame();
                    Frame();
                    Assert.That(Frame, new NotConstraint(new AllocatingGCMemoryConstraint()));

                    void Frame()
                    {
                        comparison.Record(FlightModel.GripDrift, true, 80f, tuning.Display);
                        comparison.Show(tuning, 0.001f);
                        comparison.LayoutFor(screen);
                        status.Show(true, 0f, false, true, tuning.Display);
                        status.DrawingFor(screen);
                    }
                });
            }
            finally
            {
                Object.DestroyImmediate(status.gameObject);
            }
        }

        [Test]
        public void NewSpeedDoesNotTakeANewLayout()
        {
            WithComparison(comparison =>
            {
                var screen = new Vector2(1920f, 1080f);
                Record(comparison, FlightModel.Hover, true, 10f);
                var layout = comparison.LayoutFor(screen);
                Record(comparison, FlightModel.Hover, true, 75f);
                Assert.That(comparison.LayoutFor(screen), Is.SameAs(layout));
                Assert.That(layout.Drawing.Texts.Select(text => text.Words), Has.Some.EqualTo("Vitesse 75 m/s     Max 75 m/s"));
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

        private static void AssertSame(ScreenDrawing shown, ScreenDrawing expected, string what)
        {
            Assert.That(shown.Boxes, Is.EqualTo(expected.Boxes), what);
            Assert.That(shown.Texts, Is.EqualTo(expected.Texts), what);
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
