using System;
using System.Linq;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;

namespace Afterburn.Sim.Tests
{
    /// <summary>The panel in a real flight, with a keyboard and a mouse. The flight starts in Grip + Drift.</summary>
    public sealed class SettingsPanelTests : InputTestFixture
    {
        private Keyboard keyboard;
        private Mouse mouse;
        private SoloFlight solo;
        private SettingsPanel panel;
        private FlightComparison comparison;

        public override void Setup()
        {
            base.Setup();
            Assert.That(SavedSettings.Key, Is.EqualTo(SeparateSavedSettings.Key), "These would be the player's own.");
            PlayerPrefs.DeleteKey(SavedSettings.Key);
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
        }

        public override void TearDown()
        {
            PlayerPrefs.DeleteKey(SavedSettings.Key);
            base.TearDown();
        }

        private static Vector2 WholeScreen => new Vector2(Screen.width, Screen.height);

        private SettingsPanelLayout Layout => panel.LayoutFor(WholeScreen);

        private FlightSettings InTheGame => solo.Simulation.Settings;

        [Test]
        public void KeyAndButtonOpenAndCloseIt()
        {
            WithFlight(() =>
            {
                Assert.That(panel.IsOpen, Is.False);
                foreach (var open in new[] { true, false, true, false })
                {
                    Tap(keyboard.oKey);
                    Assert.That(panel.IsOpen, Is.EqualTo(open));
                }
                foreach (var open in new[] { true, false })
                {
                    Click(Layout.Button.center);
                    Assert.That(panel.IsOpen, Is.EqualTo(open));
                }
            });
        }

        [Test]
        public void OpeningFreesTheMouseAndClosingGivesItBack([Values] bool steered)
        {
            var asset = FlightWorld.Load<InputActionAsset>("Client/FlightControls.inputactions");
            var mouseLock = new SimulatedMouseLock();
            var owner = new GameObject();
            var controls = new PlayerControls(asset, mouseLock);
            try
            {
                using var world = new FlightWorld();
                var alone = owner.AddComponent<SettingsPanel>();
                alone.Begin(asset, controls, world.Simulation, owner.AddComponent<FlightComparison>());
                mouseLock.On = steered;
                foreach (var open in new[] { true, false, true })
                {
                    Press(keyboard.oKey);
                    alone.Read();
                    Release(keyboard.oKey);
                    Assert.That(alone.IsOpen, Is.EqualTo(open));
                    Assert.That(mouseLock.On, Is.EqualTo(!open && steered));
                }
                alone.Close();
                Assert.That(mouseLock.On, Is.EqualTo(steered));
                alone.Close();
                Assert.That(mouseLock.On, Is.EqualTo(steered), "It was closed already.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
                controls.Dispose();
            }
        }

        [Test]
        public void ItNeverShowsWithTheListOfControls()
        {
            WithFlight(() =>
            {
                Assert.That(comparison.ShowsControls, Is.True, "The list shows at the start.");
                Tap(keyboard.oKey);
                Assert.That(comparison.ShowsControls, Is.False);
                Tap(keyboard.tabKey);
                Assert.That(solo.Simulation.Model, Is.EqualTo(FlightModel.Hover));
                Assert.That(comparison.ShowsControls, Is.False, "Another flight model must not bring it back.");

                Tap(keyboard.hKey);
                Assert.That(comparison.ShowsControls, Is.True);
                Assert.That(panel.IsOpen, Is.False);
                Tap(keyboard.oKey);
                Assert.That(comparison.ShowsControls, Is.False);
                Assert.That(panel.IsOpen, Is.True);
            });
        }

        [Test]
        public void DraggedSliderReachesTheGameTheDisplayAndTheNextSession()
        {
            var asset = FlightWorld.Load<GameTuning>("Tuning/GameTuning.asset");
            var before = JsonUtility.ToJson(asset.Values);
            WithFlight(() =>
            {
                Tap(keyboard.oKey);
                Drag(FlightSetting.DashSpeed, 185f, release: false);
                Assert.That(InTheGame, Is.EqualTo(Only(FlightSetting.DashSpeed, 185f)));
                Assert.That(solo.Simulation.Tuning.Dash.Speed, Is.EqualTo(185f));
                Assert.That(Words(Layout.Drawing), Has.Exactly(1).EqualTo("185 m/s"));
                Assert.That(Words(comparison.LayoutFor(WholeScreen).Drawing), Has.Exactly(1).EqualTo("Plafond 265 m/s : ON"));
                Assert.That(PlayerPrefs.HasKey(SavedSettings.Key), Is.False, "It is saved when the player lets go.");

                // Far outside of the panel it still follows, up to its end.
                MoveTo(new Vector2(Screen.width - 1f, 1f));
                Assert.That(InTheGame, Is.EqualTo(Only(FlightSetting.DashSpeed, 220f)));
                Release(mouse.leftButton);
                RunFrame();
                MoveTo(Layout.Tracks[FlightSetting.DashSpeed].center);
                Assert.That(InTheGame, Is.EqualTo(Only(FlightSetting.DashSpeed, 220f)), "It follows without the button.");
                Assert.That(SavedSettings.Load(), Is.EqualTo(InTheGame));
            });
            WithFlight(() =>
            {
                Assert.That(panel.IsOpen, Is.False);
                Assert.That(InTheGame, Is.EqualTo(Only(FlightSetting.DashSpeed, 220f)));
                Assert.That(solo.Simulation.Tuning.Dash.Speed, Is.EqualTo(220f));
            });
            Assert.That(JsonUtility.ToJson(asset.Values), Is.EqualTo(before), "The asset has changed.");
            Assert.That(EditorUtility.IsDirty(asset), Is.False);
        }

        [Test]
        public void DraggingDoesNotSteerAndTheShipCanStillBeFlown()
        {
            WithFlight(() =>
            {
                Tap(keyboard.oKey);
                var ship = solo.Simulation.Ships[0];
                var rotation = ship.Rotation;
                Drag(FlightSetting.TurnSensitivity, 200f, release: false);
                foreach (var share in new[] { 0.1f, 0.9f, 0.5f })
                    MoveTo(new Vector2(Screen.width * share, Screen.height * share));
                Assert.That(ship.Rotation, Is.EqualTo(rotation));
                Assert.That(ship.Velocity.magnitude, Is.LessThan(0.01f));

                Press(keyboard.wKey);
                Press(keyboard.rightArrowKey);
                for (var frame = 0; frame < 5; frame++)
                    RunFrame();
                Assert.That(ship.Velocity.magnitude, Is.GreaterThan(1f));
                Assert.That(Quaternion.Angle(ship.Rotation, rotation), Is.GreaterThan(1f));
                Release(mouse.leftButton);
            });
        }

        [Test]
        public void EachFlightModelHasItsOwnValues()
        {
            WithFlight(() =>
            {
                Tap(keyboard.oKey);
                Drag(FlightSetting.CruiseSpeed, 120f);
                Tap(keyboard.tabKey);
                Assert.That(solo.Simulation.Model, Is.EqualTo(FlightModel.Hover));
                Assert.That(Words(Layout.Drawing), Has.None.EqualTo("120 m/s"));
                Assert.That(solo.Simulation.Tuning.GripDrift.MaxSpeed, Is.EqualTo(80f));
                Drag(FlightSetting.CruiseSpeed, 60f);

                Click(Layout.ResetButton.center);
                Assert.That(InTheGame, Is.EqualTo(Only(FlightSetting.CruiseSpeed, 120f)));
                Assert.That(SavedSettings.Load(), Is.EqualTo(InTheGame));
                // With a click on its tab, which still works beside an open panel.
                ClickFromBottom(comparison.ModelTabs[FlightModels.PlaceOf(FlightModel.GripDrift)].center);
                Assert.That(solo.Simulation.Model, Is.EqualTo(FlightModel.GripDrift));
                Assert.That(panel.IsOpen, Is.True);
                Assert.That(Words(Layout.Drawing), Has.Exactly(1).EqualTo("120 m/s"));
                Assert.That(solo.Simulation.Tuning.GripDrift.MaxSpeed, Is.EqualTo(120f));

                Click(Layout.ResetButton.center);
                Assert.That(InTheGame, Is.EqualTo(FlightSettings.None));
                Assert.That(PlayerPrefs.HasKey(SavedSettings.Key), Is.False);
            });
        }

        [Test]
        public void AnotherFlightModelTakesTheSliderOutOfTheHand()
        {
            WithFlight(() =>
            {
                Tap(keyboard.oKey);
                Drag(FlightSetting.Gravity, 70f, release: false);
                Tap(keyboard.tabKey);
                RunFrame();
                MoveTo(Vector2.zero);
                Assert.That(InTheGame, Is.EqualTo(Only(FlightSetting.Gravity, 70f)));
                Assert.That(SavedSettings.Load(), Is.EqualTo(InTheGame));
                Release(mouse.leftButton);
            });
        }

        [Test]
        public void ClosingItInTheMiddleKeepsTheValue()
        {
            WithFlight(() =>
            {
                Tap(keyboard.oKey);
                Drag(FlightSetting.Gravity, 70f, release: false);
                Tap(keyboard.oKey);
                MoveTo(Vector2.zero);
                Release(mouse.leftButton);
                Assert.That(InTheGame, Is.EqualTo(Only(FlightSetting.Gravity, 70f)));
                Assert.That(SavedSettings.Load(), Is.EqualTo(InTheGame));
            });
        }

        [Test]
        public void SliderBackAtItsOriginalPlaceFollowsTheTuningAgain()
        {
            WithFlight(() =>
            {
                Tap(keyboard.oKey);
                Drag(FlightSetting.Gravity, 70f);
                Drag(FlightSetting.Gravity, 45f);
                Assert.That(InTheGame, Is.EqualTo(FlightSettings.None));
            });
        }

        /// <summary>
        /// 137 is between two steps, 160 beyond the end, and the shares are not exactly 15, 30 and 60 %.
        /// </summary>
        [TestCase(FlightSetting.DashSpeed, 137f, 135f)]
        [TestCase(FlightSetting.CruiseSpeed, 160f, 150f)]
        [TestCase(FlightSetting.DashKept, 0.15f, 15f)]
        [TestCase(FlightSetting.DashKept, 0.3f, 30f)]
        [TestCase(FlightSetting.DashKept, 0.6f, 60f)]
        public void OriginalThatTheSliderCannotHaveIsWhereItIsNearest(FlightSetting setting, float original, float nearest)
        {
            WithFlight(() =>
            {
                var tuning = solo.Simulation.Originals;
                if (setting == FlightSetting.DashSpeed)
                    tuning.Dash.Speed = original;
                else if (setting == FlightSetting.CruiseSpeed)
                    tuning.GripDrift.MaxSpeed = original;
                else
                    tuning.GripDrift.DashKept = original;
                Tap(keyboard.oKey);
                Drag(setting, 90f);
                Assert.That(InTheGame, Is.EqualTo(Only(setting, 90f)));
                Drag(setting, nearest);
                Assert.That(InTheGame, Is.EqualTo(FlightSettings.None));
            });
        }

        /// <summary>The originals may become what the player had found.</summary>
        [Test]
        public void SavedValueThatIsTheOriginalNowIsForgotten()
        {
            PlayerPrefs.SetString(SavedSettings.Key, "1;Hover.DashKept=100;GripDrift.CruiseSpeed=80;GripDrift.Gravity=20");
            WithFlight(() =>
            {
                Assert.That(InTheGame, Is.EqualTo(Only(FlightSetting.Gravity, 20f)));
                Assert.That(PlayerPrefs.GetString(SavedSettings.Key), Is.EqualTo("1;GripDrift.Gravity=20"));
            });
        }

        [Test]
        public void ClickWithinOneFrameMovesTheSlider()
        {
            WithFlight(() =>
            {
                Tap(keyboard.oKey);
                var layout = Layout;
                Move(mouse.position, FromBottom(new Vector2(
                    layout.PlaceOf(FlightSetting.CruiseSpeed, 110f), layout.Tracks[FlightSetting.CruiseSpeed].center.y)));
                Press(mouse.leftButton, queueEventOnly: true);
                Release(mouse.leftButton, queueEventOnly: true);
                InputSystem.Update();
                RunFrame();
                Assert.That(InTheGame, Is.EqualTo(Only(FlightSetting.CruiseSpeed, 110f)));
                Assert.That(SavedSettings.Load(), Is.EqualTo(InTheGame));
                MoveTo(Vector2.zero);
                Assert.That(InTheGame, Is.EqualTo(Only(FlightSetting.CruiseSpeed, 110f)), "It still follows the mouse.");
            });
        }

        [Test]
        public void ClickBesideTheSlidersChangesNothing()
        {
            WithFlight(() =>
            {
                Tap(keyboard.oKey);
                var layout = Layout;
                Click(layout.Panel.min + Vector2.one);
                Click(new Vector2(layout.Panel.center.x, layout.Tracks[FlightSetting.CruiseSpeed].yMin - 2f));
                Click(Vector2.one);
                Assert.That(InTheGame, Is.EqualTo(FlightSettings.None));
                Assert.That(panel.IsOpen, Is.True);
                Assert.That(solo.Simulation.Model, Is.EqualTo(FlightModel.GripDrift));
            });
        }

        [Test]
        public void DamagedSaveStillFlies()
        {
            PlayerPrefs.SetString(SavedSettings.Key, "1;GripDrift.CruiseSpeed=NaN;GripDrift.DashSpeed=1e9;GripDrift.Gravity=20");
            WithFlight(() =>
            {
                Assert.That(InTheGame, Is.EqualTo(Only(FlightSetting.Gravity, 20f)));
                Press(keyboard.wKey);
                for (var frame = 0; frame < 50; frame++)
                    RunFrame();
                Assert.That(solo.Simulation.Ships[0].Velocity.magnitude, Is.InRange(1f, 80.1f));
            });
        }

        [Test]
        public void CopyHandsOutTheTextAndSaysSo()
        {
            WithFlight(() =>
            {
                string copied = null;
                panel.Clipboard = text => copied = text;
                Tap(keyboard.oKey);
                Drag(FlightSetting.CruiseSpeed, 95f);
                Assert.That(Words(Layout.Drawing), Has.Exactly(1).EqualTo("Copier mes réglages"));
                Click(Layout.CopyButton.center);
                Assert.That(copied, Is.EqualTo(SettingsLook.Describe(InTheGame, FlightWorld.Tuning)));
                Assert.That(Words(Layout.Drawing), Has.Exactly(1).EqualTo("Copié !"));
                Drag(FlightSetting.CruiseSpeed, 100f);
                Assert.That(Words(Layout.Drawing), Has.None.EqualTo("Copié !"), "The copy is not up to date.");
            });
        }

        [Test]
        public void CopiedTextHasEveryValueAndMarksTheChangedOnes()
        {
            var settings = Only(FlightSetting.CruiseSpeed, 95f).With(FlightModel.GripDrift, FlightSetting.DriftSensitivity, 150f)
                .With(FlightModel.Rocket, FlightSetting.Acceleration, 200f);
            var lines = SettingsLook.Describe(settings, FlightWorld.Tuning).Split('\n');
            Assert.That(lines.Where(line => line.StartsWith("*")), Is.EqualTo(new[]
            {
                "* Accélération : 200 m/s² (130 m/s²)",
                "* Vitesse de croisière : 95 m/s (80 m/s)",
                "* Sensibilité du drift : 150 % (100 %)",
            }));
            Assert.That(lines.Where(line => line.StartsWith("MODE")), Is.EqualTo(FlightModels.Offered.Select(FlightModelLook.Title)));
            Assert.That(lines.Count(line => line.StartsWith("  ") || line.StartsWith("* ")), Is.EqualTo(6 + 6 + 7));
            Assert.That(lines, Has.Exactly(1).EqualTo("  Force du dash : 135 m/s").Or.Exactly(3).EqualTo("  Force du dash : 135 m/s"));
        }

        [Test]
        public void FrameWithNothingNewLeavesNoGarbage()
        {
            WithFlight(() =>
            {
                Tap(keyboard.oKey);
                Drag(FlightSetting.CruiseSpeed, 95f);
                var screen = WholeScreen;
                panel.LayoutFor(screen);
                panel.LayoutFor(screen);
                Assert.That(() => { panel.LayoutFor(screen); }, new NotConstraint(new AllocatingGCMemoryConstraint()));
            });
        }

        private sealed class SimulatedMouseLock : MouseLock
        {
            public override bool On { get; set; }
        }

        private static FlightSettings Only(FlightSetting setting, float value) =>
            FlightSettings.None.With(FlightModel.GripDrift, setting, value);

        private static string[] Words(ScreenDrawing drawing) => drawing.Texts.Select(text => text.Words).ToArray();

        private void WithFlight(Action test) => SoloFlightTests.WithFlight((flight, shown, _) =>
        {
            solo = flight;
            comparison = shown;
            panel = flight.GetComponent<SettingsPanel>();
            test();
        });

        private void RunFrame() => SoloFlightTests.RunFrame(solo);

        /// <summary>One frame with the key down, as in the game, and one without.</summary>
        private void Tap(KeyControl key)
        {
            Press(key);
            RunFrame();
            Release(key);
            RunFrame();
        }

        /// <summary>Takes a slider where it is, and pulls it to a value.</summary>
        private void Drag(FlightSetting setting, float value, bool release = true)
        {
            var layout = Layout;
            var y = layout.Tracks[setting].center.y;
            var start = InTheGame.Of(solo.Simulation.Model, setting)
                ?? FlightSliders.Of(solo.Simulation.Model, setting).Original(FlightWorld.Tuning);
            Move(mouse.position, FromBottom(new Vector2(layout.PlaceOf(setting, start), y)));
            Press(mouse.leftButton);
            RunFrame();
            MoveTo(new Vector2(layout.PlaceOf(setting, value), y));
            if (!release)
                return;
            Release(mouse.leftButton);
            RunFrame();
        }

        private void MoveTo(Vector2 position)
        {
            Move(mouse.position, FromBottom(position));
            RunFrame();
        }

        private void Click(Vector2 position) => ClickFromBottom(FromBottom(position));

        private void ClickFromBottom(Vector2 position)
        {
            Move(mouse.position, position);
            Press(mouse.leftButton);
            RunFrame();
            Release(mouse.leftButton);
            RunFrame();
        }

        private static Vector2 FromBottom(Vector2 position) => new Vector2(position.x, Screen.height - position.y);
    }
}
