using System.Collections.Generic;
using System.Linq;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterburn.Sim.Tests
{
    public sealed class ArenaChoiceTests : InputTestFixture
    {
        private const int TestRoom = 0;
        private const int Mine = 1;
        private const int Wrecks = 2;

        private static readonly Vector2[] Sizes =
        {
            new Vector2(640f, 360f), new Vector2(977f, 492f), new Vector2(1280f, 720f), new Vector2(1920f, 1080f),
            new Vector2(2560f, 1440f), new Vector2(3440f, 1440f), new Vector2(600f, 800f), new Vector2(400f, 900f),
        };

        private ArenaChoice choice;

        private static DisplayTuning Tuning => FlightWorld.Tuning.Display;

        private static IEnumerable<FlightModel> Models => FlightModels.Offered;

        public override void TearDown()
        {
            if (choice != null)
                Object.DestroyImmediate(choice.gameObject);
            base.TearDown();
        }

        [Test]
        public void TestRoomAndMineCanBeChosen()
        {
            Assert.That(ArenaScenes.All.Select(arena => arena.Name), Is.EqualTo(new[] { "Salle de test", "Mine", "Épaves" }));
            Assert.That(ArenaScenes.All[TestRoom].Exists);
            Assert.That(ArenaScenes.All[Mine].Exists);
            for (var i = 0; i < ArenaScenes.All.Count; i++)
                Assert.That(ArenaScenes.IndexOf(ArenaScenes.All[i].Scene), Is.EqualTo(i));
        }

        [Test]
        public void ArenaWithoutASceneSaysSoAndIsSkipped()
        {
            var missing = new ArenaScenes.Arena("Lune", "Assets/Afterburn/Client/Moon.unity");
            Assert.That(missing.Exists, Is.False);
            Assert.That(missing.Label, Is.EqualTo("Lune (bientôt)"));
            Assert.That(ArenaScenes.All[Mine].Label, Is.EqualTo("Mine"));

            var visited = new[] { ArenaScenes.After(TestRoom), ArenaScenes.After(ArenaScenes.After(TestRoom)) };
            Assert.That(visited[0], Is.EqualTo(Mine));
            Assert.That(visited[1], Is.EqualTo(ArenaScenes.All[Wrecks].Exists ? Wrecks : TestRoom));
        }

        [Test]
        public void KeyAndButtonAskForTheNextArenaOnce()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var gamepad = InputSystem.AddDevice<Gamepad>();
            Begin(TestRoom);
            Assert.That(Read(), Is.Null);
            Press(keyboard.cKey);
            Assert.That(Read(), Is.EqualTo(ArenaScenes.All[Mine].Scene));
            Release(keyboard.cKey);
            Assert.That(Read(), Is.Null, "One press is one change.");
            Press(gamepad.selectButton);
            Assert.That(Read(), Is.EqualTo(ArenaScenes.All[Mine].Scene));
        }

        [Test]
        public void ClickAsksForItsArenaAndForNothingElse()
        {
            var mouse = InputSystem.AddDevice<Mouse>();
            Begin(TestRoom);
            Assert.That(Click(choice.Places[Mine].center, false), Is.EqualTo((ArenaScenes.All[Mine].Scene, true)));
            Assert.That(Click(choice.Places[TestRoom].center, false), Is.EqualTo(((string)null, true)), "Already there.");
            Assert.That(Click(new Vector2(1f, 1f), false), Is.EqualTo(((string)null, false)));
            Assert.That(Click(choice.Places[Mine].center, true), Is.EqualTo(((string)null, false)), "The mouse steers.");
            if (!ArenaScenes.All[Wrecks].Exists)
                Assert.That(Click(choice.Places[Wrecks].center, false), Is.EqualTo(((string)null, true)));

            (string, bool) Click(Vector2 position, bool mouseCaptured)
            {
                Move(mouse.position, position);
                PressAndRelease(mouse.leftButton);
                Press(mouse.leftButton);
                var arena = choice.Read(mouseCaptured, out var clicked);
                Release(mouse.leftButton);
                return (arena, clicked);
            }
        }

        [Test]
        public void KeyIsNotUsedForAnythingElse()
        {
            var asset = FlightWorld.Load<InputActionAsset>("Client/FlightControls.inputactions");
            foreach (var binding in asset.FindAction("NextArena").bindings)
                Assert.That(asset.bindings.Count(other => other.path == binding.path), Is.EqualTo(1), binding.path);
        }

        [Test]
        public void RowIsReadableAndCoversNothing(
            [ValueSource(nameof(Sizes))] Vector2 screen, [ValueSource(nameof(Models))] FlightModel model,
            [Values] bool sliders)
        {
            var (drawing, _) = ArenaChoice.Draw(screen, Mine, Tuning);
            Assert.That(drawing.Texts.Select(text => text.Words),
                Is.EqualTo(ArenaScenes.All.Select(arena => arena.Label).Prepend(ArenaChoice.Reminder)));
            foreach (var text in drawing.Texts)
            {
                var size = ScreenDrawing.Measure(text.Words, text.FontSize);
                Assert.That(size.x, Is.LessThanOrEqualTo(text.Place.width), text.Words);
                Assert.That(text.FontSize, Is.GreaterThanOrEqualTo(8), text.Words);
            }

            var above = new FlightComparisonLayout(screen, Tuning, model, true, 200f, true, !sliders);
            var panel = new SettingsPanelLayout(
                above, Tuning, sliders, model, FlightSettings.None, FlightWorld.Tuning, FlightSettings.None,
                copied: false);
            var others = above.Drawing.Boxes.Concat(panel.Drawing.Boxes)
                .Concat(FlightStatus.Draw(screen, false, 1.98f, true, true, Tuning).Boxes).Select(box => box.place)
                .Append(ScreenLayoutTests.Ship(screen)).ToArray();
            foreach (var (place, _) in drawing.Boxes)
            {
                Assert.That(place.xMin, Is.GreaterThanOrEqualTo(0f));
                Assert.That(place.xMax, Is.LessThanOrEqualTo(screen.x));
                Assert.That(others.Where(other => other.Overlaps(place)), Is.Empty);
            }
        }

        // The Game view of the editor can be zoomed. It then cuts off its edges, and the game cannot know.
        [Test]
        public void RowStaysVisibleWhenTheGameViewIsZoomed()
        {
            var screen = new Vector2(977f, 492f);
            foreach (var (place, _) in ArenaChoice.Draw(screen, Mine, Tuning).drawing.Boxes)
            {
                Assert.That(place.xMin, Is.GreaterThanOrEqualTo(screen.x / 6f));
                Assert.That(place.xMax, Is.LessThanOrEqualTo(screen.x * 5f / 6f));
            }
        }

        [Test]
        public void OnlyTheArenaOfThisFlightStandsOut([Values(TestRoom, Mine)] int current)
        {
            var (drawing, places) = ArenaChoice.Draw(new Vector2(1920f, 1080f), current, Tuning);
            Assert.That(drawing.Boxes.Where(box => box.color == ScreenDrawing.Accent).Select(box => box.place),
                Is.EqualTo(new[] { places[current] }));
        }

        private void Begin(int arena)
        {
            choice = new GameObject("Arena choice").AddComponent<ArenaChoice>();
            choice.Begin(FlightWorld.Load<InputActionAsset>("Client/FlightControls.inputactions"), Tuning,
                ArenaScenes.All[arena].Scene);
        }

        private string Read() => choice.Read(mouseCaptured: false, out _);
    }
}
