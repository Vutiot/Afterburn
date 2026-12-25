using System.Collections.Generic;
using System.Linq;
using Afterburn.Client;
using Afterburn.Net;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterburn.Sim.Tests
{
    public sealed class MultiplayerPanelTests : InputTestFixture
    {
        private static readonly Vector2[] Sizes =
        {
            new Vector2(640f, 360f), new Vector2(1280f, 720f), new Vector2(1920f, 1080f), new Vector2(3440f, 1440f),
            new Vector2(600f, 800f), new Vector2(400f, 900f),
        };

        private static readonly (SessionState state, bool host, SessionEnd? problem)[] Situations =
        {
            (SessionState.Off, false, null), (SessionState.Off, false, SessionEnd.HostNotFound),
            (SessionState.Off, false, SessionEnd.UnknownArena), (SessionState.Waiting, true, null),
            (SessionState.Joining, false, null), (SessionState.Playing, true, null), (SessionState.Playing, false, null),
        };

        private static DisplayTuning Tuning => FlightWorld.Tuning.Display;

        [Test]
        public void EveryTextFitsItsPlaceInsideTheScreen(
            [ValueSource(nameof(Sizes))] Vector2 screen, [NUnit.Framework.Range(0, 6)] int situation, [Values] bool open)
        {
            var drawing = Layout(screen, situation, open).Drawing;
            foreach (var (place, _) in drawing.Boxes)
                ScreenLayoutTests.AssertInside(place, screen, "A box");
            foreach (var text in drawing.Texts)
            {
                ScreenLayoutTests.AssertInside(text.Place, screen, text.Words);
                Assert.That(ScreenDrawing.Measure(text.Words, text.FontSize).x,
                    Is.LessThanOrEqualTo(text.Place.width + 0.01f), text.Words);
            }
        }

        [Test]
        public void ClosedPanelCoversNothing(
            [ValueSource(nameof(Sizes))] Vector2 screen, [NUnit.Framework.Range(0, 6)] int situation)
        {
            var label = Layout(screen, situation, false).Label;
            var comparison = new FlightComparisonLayout(screen, Tuning, FlightModel.GripDrift, true, 220f, false, true);
            var settings = new SettingsPanelLayout(
                comparison, Tuning, false, FlightModel.GripDrift, FlightSettings.None, FlightWorld.Tuning,
                FlightSettings.None, false);
            var others = new Dictionary<string, IEnumerable<Rect>>
            {
                ["comparison"] = comparison.Drawing.Boxes.Select(box => box.place),
                ["settings"] = new[] { settings.Button },
                ["status"] = ScreenLayoutTests.Status(FlightModel.GripDrift, screen).Boxes.Select(box => box.place),
                ["arenas"] = ArenaChoice.Draw(screen, 0, Tuning).drawing.Boxes.Select(box => box.place),
                ["ship"] = new[] { ScreenLayoutTests.Ship(screen) },
            };
            foreach (var (name, places) in others)
                Assert.That(places.Any(place => ScreenLayoutTests.Overlap(place, label)), Is.False, name);
        }

        [TestCase("192.168.1.12", true)]
        [TestCase("192.168.1", false)]
        [TestCase("192.168.1.300", false)]
        [TestCase("", false)]
        [TestCase("1.2.3.", false)]
        public void OnlyWholeAddressesCanBeJoined(string address, bool allowed) =>
            Assert.That(MultiplayerPanel.IsAddress(address), Is.EqualTo(allowed));

        [Test]
        public void TypingAnAddress()
        {
            Assert.That("10,0a.0 .7x\b8".Aggregate("", MultiplayerPanel.Typed), Is.EqualTo("10.0.0.8"));
            Assert.That(MultiplayerPanel.Typed("", '\b'), Is.EqualTo(""));
            Assert.That(MultiplayerPanel.Typed("255.255.255.255", '1'), Is.EqualTo("255.255.255.255"));
        }

        [Test]
        public void KeyOpensAndClosesThePanelInFlight()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            SoloFlightTests.WithFlight((solo, _, _) =>
            {
                var panel = solo.GetComponent<MultiplayerPanel>();
                foreach (var open in new[] { true, false })
                {
                    PressAndRelease(keyboard.jKey);
                    SoloFlightTests.RunFrame(solo);
                    Assert.That(panel.IsOpen, Is.EqualTo(open));
                }
            });
        }

        [Test]
        public void EscapeClosesThePanel()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            SoloFlightTests.WithFlight((solo, _, _) =>
            {
                var panel = solo.GetComponent<MultiplayerPanel>();
                PressAndRelease(keyboard.jKey);
                SoloFlightTests.RunFrame(solo);
                Assert.That(panel.IsOpen, Is.True);
                PressAndRelease(keyboard.escapeKey);
                SoloFlightTests.RunFrame(solo);
                Assert.That(panel.IsOpen, Is.False);
            });
        }

        [Test]
        public void LastButtonOfEveryPanelClosesIt([NUnit.Framework.Range(0, 6)] int situation)
        {
            var layout = Layout(new Vector2(1920f, 1080f), situation, true);
            Assert.That(layout.Drawing.Texts.Last().Words, Is.EqualTo(MultiplayerLayout.CloseButton));
            Assert.That(layout.Drawing.Texts.Last().Place, Is.EqualTo(layout.Buttons.Last()));
            Assert.That(layout.Buttons.Count, Is.GreaterThan(1));
        }

        [Test]
        public void HiddenLabelComesBackWhenItMatters([NUnit.Framework.Range(0, 6)] int situation, [Values] bool open)
        {
            var (state, host, problem) = Situations[situation];
            var hidden = new MultiplayerLayout(Sizes[0], Tuning, open, state, host, problem, "", null, hidesLabel: true);
            var shown = new MultiplayerLayout(Sizes[0], Tuning, open, state, host, problem, "", null);
            var matters = open || problem != null || state is SessionState.Waiting or SessionState.Joining;
            Assert.That(hidden.ShowsLabel, Is.EqualTo(matters));
            Assert.That(hidden.Drawing.Texts.Count, Is.EqualTo(shown.Drawing.Texts.Count - (matters ? 0 : 1)));
            Assert.That(hidden.Label, Is.EqualTo(shown.Label), "What stands above it stays where it is.");
        }

        [Test]
        public void OnlyOnePanelIsOpenAtATime()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            SoloFlightTests.WithFlight((solo, _, _) =>
            {
                var panel = solo.GetComponent<MultiplayerPanel>();
                var settings = solo.GetComponent<SettingsPanel>();
                // The settings have nothing to show before the first tick.
                SoloFlightTests.RunFrame(solo);
                settings.Toggle();
                Assert.That(settings.IsOpen, Is.True);
                PressAndRelease(keyboard.jKey);
                SoloFlightTests.RunFrame(solo);
                Assert.That((panel.IsOpen, settings.IsOpen), Is.EqualTo((true, false)));
                settings.Toggle();
                // Without this, the key would still count as just pressed.
                InputSystem.Update();
                SoloFlightTests.RunFrame(solo);
                Assert.That((panel.IsOpen, settings.IsOpen), Is.EqualTo((false, true)));
            });
        }

        [Test]
        public void NoOtherActionUsesTheKeysOfThisPanel()
        {
            // MatchFlight forgets these while the panel is open.
            var forgotten = new[] { "ForceField", "Grapple" };
            var asset = FlightWorld.Load<InputActionAsset>("Client/FlightControls.inputactions");
            foreach (var action in asset.actionMaps.Single().actions.Where(action => action.name.Contains("Multiplayer")))
            {
                Assert.That(action.bindings, Is.Not.Empty);
                foreach (var binding in action.bindings)
                    Assert.That(asset.bindings.Count(other =>
                        other.path == binding.path && !forgotten.Contains(other.action)), Is.EqualTo(1), binding.path);
            }
        }

        private static MultiplayerLayout Layout(Vector2 screen, int situation, bool open)
        {
            var (state, host, problem) = Situations[situation];
            return new MultiplayerLayout(screen, Tuning, open, state, host, problem, "255.255.255.255", "255.255.255.255");
        }

        [TestCase("192.168.1.20", "192.168.1.20")]
        [TestCase(" 192.168.1.20 \n", "192.168.1.20")]
        [TestCase("192,168,1,20", "192.168.1.20")]
        [TestCase("192.168.100.2000", "192.168.100.200")]
        [TestCase("", "")]
        [TestCase(null, "")]
        public void AnAddressFromAPhoneKeyboardKeepsOnlyWhatAnAddressHas(string text, string expected) =>
            Assert.That(MultiplayerPanel.AddressIn(text), Is.EqualTo(expected));

        [Test]
        public void PhonePanelFitsAndItsAddressFieldTouchesNoButton(
            [ValueSource(nameof(Sizes))] Vector2 screen, [NUnit.Framework.Range(0, 6)] int situation)
        {
            var (state, host, problem) = Situations[situation];
            var layout = new MultiplayerLayout(
                screen, Tuning, true, state, host, problem, "255.255.255.255", "255.255.255.255", phone: true);
            foreach (var (place, _) in layout.Drawing.Boxes)
                ScreenLayoutTests.AssertInside(place, screen, "A box");
            foreach (var text in layout.Drawing.Texts)
                Assert.That(ScreenDrawing.Measure(text.Words, text.FontSize).x,
                    Is.LessThanOrEqualTo(text.Place.width + 0.01f), text.Words);
            Assert.That(layout.AddressField.width > 0f, Is.EqualTo(state == SessionState.Off));
            Assert.That(layout.Buttons.Any(button => button.Overlaps(layout.AddressField)), Is.False);
        }
    }
}
