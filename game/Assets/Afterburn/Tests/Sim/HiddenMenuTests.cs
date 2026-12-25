using System;
using System.Collections.Generic;
using System.Linq;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;

namespace Afterburn.Sim.Tests
{
    /// <summary>
    /// The player can take everything off the screen that is there to choose how to fly. Its keys still work, and none
    /// of them acts without a sign. The flight starts in Grip + Drift.
    /// </summary>
    public sealed class HiddenMenuTests : InputTestFixture
    {
        private const string Speed = "Vitesse 0 m/s     Max 0 m/s";
        private const string HowToShow = "Affichage OFF (I)";

        private static readonly Vector2 Usual = new Vector2(1920f, 1080f);

        private static readonly Vector2[] Sizes =
        {
            new Vector2(640f, 360f), new Vector2(977f, 492f), new Vector2(1280f, 720f), new Vector2(1920f, 1080f),
            new Vector2(2560f, 1440f), new Vector2(3440f, 1440f), new Vector2(600f, 800f), new Vector2(400f, 900f),
        };

        private Keyboard keyboard;
        private Mouse mouse;
        private SoloFlight solo;
        private FlightComparison comparison;
        private SettingsPanel panel;
        private ArenaChoice arenas;

        private static GameTuningData Tuning => FlightWorld.Tuning;

        private static IEnumerable<FlightModel> Models => FlightModels.Offered;

        public override void Setup()
        {
            base.Setup();
            Assert.That(SavedSettings.Key, Is.EqualTo(SeparateSavedSettings.Key), "These would be the player's own.");
            SavedSettings.HidesMenu = false;
            ArenaChoice.BeginSession();
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
        }

        public override void TearDown()
        {
            SavedSettings.HidesMenu = false;
            base.TearDown();
        }

        [Test]
        public void KeyHidesEverythingButTheSpeedAndBringsItBack()
        {
            WithFlight(() =>
            {
                Tap(keyboard.hKey);
                var shown = Words();
                Assert.That(shown, Has.Length.GreaterThan(5));
                Tap(keyboard.iKey);
                Assert.That(Words(), Is.EqualTo(new[] { HowToShow, Speed }), "It tells how to get back, for a moment.");
                Wait();
                Assert.That(Words(), Is.EqualTo(new[] { Speed }));
                Tap(keyboard.iKey);
                Assert.That(Words(), Is.EqualTo(shown));
            });
        }

        [Test]
        public void KeyHidesTheListOfControlsAsWell()
        {
            WithFlight(() =>
            {
                Assert.That(comparison.ShowsControls, "The list shows at the start.");
                Tap(keyboard.iKey);
                Assert.That(comparison.ShowsControls, Is.False);
            });
        }

        [Test]
        public void KeyIsFreeAndTouchesNothingInTheGame()
        {
            var asset = FlightWorld.Load<InputActionAsset>("Client/FlightControls.inputactions");
            Assert.That(asset.FindAction("ToggleMenu").bindings.Select(binding => binding.path),
                Is.EqualTo(new[] { "<Keyboard>/i" }));
            Assert.That(asset.bindings.Count(binding => binding.path == "<Keyboard>/i"), Is.EqualTo(1));

            using var controls = new PlayerControls(asset, new SimulatedMouseLock());
            Assert.That(controls.TakeMenuToggle(), Is.False);
            PressAndRelease(keyboard.iKey);
            Assert.That(controls.Read(Tuning, 0.1f), Is.EqualTo(ShipInput.None));
            Assert.That(controls.TakeMenuToggle(), Is.True);
            Assert.That(controls.TakeMenuToggle(), Is.False);
        }

        [Test]
        public void HiddenButtonsTakeNoClick()
        {
            WithFlight(() =>
            {
                var settings = panel.LayoutFor(WholeScreen).Button.center;
                var places = comparison.ModelTabs.Append(comparison.SpeedLimitButton).Concat(arenas.Places)
                    .Select(place => place.center).Append(new Vector2(settings.x, Screen.height - settings.y)).ToArray();
                Assert.That(places, Has.Length.EqualTo(3 + 1 + 3 + 1));
                Tap(keyboard.iKey);
                foreach (var place in places)
                {
                    Move(mouse.position, place);
                    Press(mouse.leftButton);
                    // An arena would try to open its scene.
                    RunFrame();
                    Release(mouse.leftButton);
                    // The click may have captured the mouse to steer.
                    Tap(keyboard.escapeKey);
                    // After every click, because the last tab is the one of the model at the start.
                    Assert.That(solo.Simulation.Model, Is.EqualTo(FlightModel.GripDrift));
                    Assert.That(solo.Simulation.SpeedLimitOn);
                    Assert.That(panel.IsOpen, Is.False);
                }
            });
        }

        [Test]
        public void KeysStillActAndSayWhatTheyChangedForAMoment()
        {
            WithFlight(() =>
            {
                Tap(keyboard.iKey);
                Wait();
                Tap(keyboard.tabKey);
                Assert.That(solo.Simulation.Model, Is.EqualTo(FlightModel.Hover));
                Assert.That(Words(), Is.EqualTo(new[] { "MODE 1 : ACTUEL", Speed }));
                comparison.Show(Tuning, 0.7f);
                Assert.That(Words(), Has.Length.EqualTo(2), "Long enough to read it.");
                comparison.Show(Tuning, 0.9f);
                Assert.That(Words(), Is.EqualTo(new[] { Speed }));

                Tap(keyboard.pKey);
                Assert.That(solo.Simulation.SpeedLimitOn, Is.False);
                Assert.That(Words(), Is.EqualTo(new[] { "Plafond 220 m/s : OFF", Speed }));
                Tap(keyboard.pKey);
                Assert.That(Words(), Is.EqualTo(new[] { "Plafond 220 m/s : ON", Speed }));
                Wait();
                Assert.That(Words(), Is.EqualTo(new[] { Speed }));
            });
        }

        [Test]
        public void ModelAndSpeedLimitThatChangeTogetherAreBothNamed()
        {
            WithFlight(() =>
            {
                Tap(keyboard.iKey);
                Press(keyboard.pKey);
                Tap(keyboard.tabKey);
                Assert.That(Words(), Is.EqualTo(new[] { "MODE 1 : ACTUEL     Plafond 220 m/s : OFF", Speed }));
            });
        }

        [Test]
        public void ListOfControlsStillOpensAndNamesTheKeyThatBringsTheRestBack()
        {
            WithFlight(() =>
            {
                Tap(keyboard.iKey);
                Tap(keyboard.hKey);
                Assert.That(Words(), Is.SupersetOf(new[] { "MODE 4 : GRIP + DRIFT", "Affichage ON / OFF", "I" }));
                Wait();
                Tap(keyboard.tabKey);
                Assert.That(comparison.ShowsControls, "Only the player closes it.");
                Assert.That(Words(), Has.Exactly(2).EqualTo("MODE 1 : ACTUEL"), "Above the list and in it.");
                Tap(keyboard.hKey);
                Assert.That(Words(), Is.EqualTo(new[] { "MODE 1 : ACTUEL", Speed }));
            });
        }

        [Test]
        public void SettingsStillOpenWithTheirKeyAndHaveNoButton()
        {
            WithFlight(() =>
            {
                Tap(keyboard.iKey);
                Wait();
                Assert.That(panel.LayoutFor(WholeScreen).Drawing.Boxes, Is.Empty);
                Tap(keyboard.oKey);
                var words = panel.LayoutFor(WholeScreen).Drawing.Texts.Select(text => text.Words).ToArray();
                Assert.That(words, Has.Exactly(1).EqualTo("RÉGLAGES : 4 GRIP + DRIFT"));
                Assert.That(words, Has.None.EqualTo("Réglages (O)"));
                Assert.That(Words(), Is.EqualTo(new[] { Speed }));
                Tap(keyboard.oKey);
                Assert.That(panel.IsOpen, Is.False);
            });
        }

        [Test]
        public void ArenaIsNamedWhenItOpensAndItsKeyStillWorks()
        {
            SavedSettings.HidesMenu = true;
            WithArena(0, () => { });
            WithArena(1, () =>
            {
                Assert.That(Words(), Is.EqualTo(new[] { "Mine", Speed }));
                Wait();
                Assert.That(Words(), Is.EqualTo(new[] { Speed }));

                Assert.That(arenas.DrawingFor(Usual), Is.Null);
                Assert.That(arenas.Places, Is.Empty);
                Press(keyboard.cKey);
                Assert.That(arenas.Read(false, out _), Is.EqualTo(ArenaScenes.All[2].Scene));
            });
        }

        [Test]
        public void EverySessionTellsOnceHowToBringTheMenuBack()
        {
            SavedSettings.HidesMenu = true;
            for (var session = 0; session < 2; session++)
            {
                ArenaChoice.BeginSession();
                WithArena(0, () => Assert.That(Words(), Is.EqualTo(new[] { $"Salle de test     {HowToShow}", Speed })));
                WithArena(1, () => Assert.That(Words(), Is.EqualTo(new[] { "Mine", Speed })));
                WithArena(0, () => Assert.That(Words(), Is.EqualTo(new[] { "Salle de test", Speed })));
            }
        }

        [Test]
        public void ChoiceIsKeptForTheNextArenaAndTheNextSession()
        {
            WithFlight(() =>
            {
                Assert.That(comparison.HidesMenu, Is.False, "It shows by default.");
                Tap(keyboard.iKey);
            });
            WithFlight(() =>
            {
                Assert.That(comparison.HidesMenu);
                Assert.That(Words(), Is.EqualTo(new[] { Speed }));
                Tap(keyboard.iKey);
            });
            WithFlight(() => Assert.That(comparison.HidesMenu, Is.False));
        }

        [Test]
        public void HiddenMenuIsSavedBesideTheSettings()
        {
            var place = SavedSettings.Key + ".HidesMenu";
            Assert.That(PlayerPrefs.HasKey(place), Is.False);
            SavedSettings.HidesMenu = true;
            Assert.That(PlayerPrefs.HasKey(place));
            Assert.That(SavedSettings.HidesMenu);
            Assert.That(SavedSettings.Load(), Is.EqualTo(FlightSettings.None));
            SavedSettings.HidesMenu = false;
            Assert.That(PlayerPrefs.HasKey(place), Is.False);
        }

        [Test]
        public void WhatIsLeftFitsTouchesNothingAndStaysInPlace(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(Sizes))] Vector2 screen,
            [Values] bool showsControls)
        {
            var usual = new FlightComparisonLayout(screen, Tuning.Display, model, true, 220f, showsControls, true);
            var layout = Hidden(
                model, screen, showsControls, $"{FlightModelLook.Title(model)}     Plafond 220 m/s : OFF");
            Assert.That(layout.Speed.y, Is.EqualTo(usual.Speed.y));
            Assert.That(layout.Speed.center.x, Is.EqualTo(screen.x / 2f).Within(1f));
            // Only a narrow window has room for a larger speed without the button beside it.
            if (showsControls && screen.x > screen.y)
                Assert.That(layout.Panel, Is.EqualTo(usual.Panel));
            AssertClear(screen, layout.Drawing);
        }

        [Test]
        public void SettingsPanelFitsBelowTheSpeed(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(Sizes))] Vector2 screen)
        {
            var above = Hidden(model, screen, false, "Plafond 220 m/s : OFF");
            var settings = Settings(above, model);
            Assert.That(settings.Button.size, Is.EqualTo(Vector2.zero));
            Assert.That(settings.Tracks.Count, Is.GreaterThanOrEqualTo(6));
            Assert.That(ScreenLayoutTests.Overlap(settings.Panel, above.Speed), Is.False);
            if (screen.x > screen.y)
                Assert.That(ScreenLayoutTests.Overlap(settings.Panel, ScreenLayoutTests.Ship(screen)), Is.False);
            AssertClear(screen, above.Drawing, settings.Drawing);

            var usual = Settings(
                new FlightComparisonLayout(screen, Tuning.Display, model, true, 220f, false, false), model);
            Assert.That(settings.Drawing.Texts.Min(text => text.FontSize),
                Is.GreaterThanOrEqualTo(usual.Drawing.Texts.Min(text => text.FontSize)));
        }

        [Test]
        public void FrameWithNothingNewLeavesNoGarbage()
        {
            WithFlight(() =>
            {
                Tap(keyboard.iKey);
                var tuning = Tuning;
                Frame();
                Frame();
                Assert.That(Frame, new NotConstraint(new AllocatingGCMemoryConstraint()));

                void Frame()
                {
                    comparison.Show(tuning, 0.001f);
                    comparison.LayoutFor(Usual);
                }
            });
        }

        private static Vector2 WholeScreen => new Vector2(Screen.width, Screen.height);

        private static FlightComparisonLayout Hidden(
            FlightModel model, Vector2 screen, bool showsControls, string notice) =>
            new FlightComparisonLayout(
                screen, Tuning.Display, model, true, 220f, showsControls, true, hidesMenu: true, notice);

        private static SettingsPanelLayout Settings(FlightComparisonLayout above, FlightModel model) =>
            new SettingsPanelLayout(
                above, Tuning.Display, true, model, FlightSettings.None, Tuning, FlightSettings.None, copied: false);

        /// <summary>With what the Ship can do now, which is always there.</summary>
        private static void AssertClear(Vector2 screen, params ScreenDrawing[] drawings)
        {
            var texts = drawings.Append(ScreenLayoutTests.Status(FlightModel.GripDrift, screen))
                .SelectMany(drawing => drawing.Texts).Where(text => text.Words != "").ToArray();
            for (var i = 0; i < texts.Length; i++)
            {
                ScreenLayoutTests.AssertInside(texts[i].Place, screen, texts[i].Words);
                Assert.That(ScreenDrawing.Measure(texts[i].Words, texts[i].FontSize).x,
                    Is.LessThanOrEqualTo(texts[i].Place.width + 0.01f), texts[i].Words);
                for (var j = 0; j < i; j++)
                {
                    Assert.That(ScreenLayoutTests.Overlap(ScreenLayoutTests.Ink(texts[i]), ScreenLayoutTests.Ink(texts[j])),
                        Is.False, $"{texts[i].Words} / {texts[j].Words}");
                }
            }
        }

        /// <summary>From the top of the screen to the bottom, without what the Ship can do now.</summary>
        private string[] Words() => comparison.LayoutFor(Usual).Drawing.Texts.Select(text => text.Words).ToArray();

        /// <summary>Until nothing that only shows for a moment is left.</summary>
        private void Wait() => comparison.Show(Tuning, 10f);

        private void WithFlight(Action test) => SoloFlightTests.WithFlight((flight, shown, _) =>
        {
            solo = flight;
            comparison = shown;
            panel = flight.GetComponent<SettingsPanel>();
            arenas = flight.GetComponent<ArenaChoice>();
            test();
        });

        /// <summary>As if the player had just opened this one of ArenaScenes.</summary>
        private void WithArena(int arena, Action test)
        {
            var owner = new GameObject("Flight");
            try
            {
                comparison = owner.AddComponent<FlightComparison>();
                arenas = owner.AddComponent<ArenaChoice>();
                arenas.Begin(
                    FlightWorld.Load<InputActionAsset>("Client/FlightControls.inputactions"), Tuning.Display,
                    ArenaScenes.All[arena].Scene);
                comparison.Record(FlightModel.GripDrift, true, 0f, Tuning.Display);
                comparison.Show(Tuning, 0f);
                test();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        private void RunFrame() => SoloFlightTests.RunFrame(solo);

        private void Tap(KeyControl key)
        {
            Press(key);
            RunFrame();
            Release(key);
            RunFrame();
        }
    }
}
