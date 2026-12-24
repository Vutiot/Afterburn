using System.Collections.Generic;
using System.Linq;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;

namespace Afterburn.Sim.Tests
{
    /// <summary>Everything written on the screen has to be readable and reachable, whatever the window.</summary>
    public sealed class ScreenLayoutTests
    {
        private const float Tolerance = 0.01f;

        private static readonly Vector2[] Sizes =
        {
            new Vector2(640f, 360f), new Vector2(977f, 492f), new Vector2(1280f, 720f), new Vector2(1920f, 1080f),
            new Vector2(2560f, 1440f), new Vector2(3440f, 1440f),
            // Narrow, like a Game view docked at the side of the editor.
            new Vector2(600f, 800f), new Vector2(400f, 900f),
        };

        private static DisplayTuning Tuning => FlightWorld.Tuning.Display;

        private static IEnumerable<FlightModel> Models => FlightModels.Offered;

        [Test]
        public void EveryTextFitsItsPlaceInsideTheScreen(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(Sizes))] Vector2 screen,
            [Values] bool showsControls)
        {
            foreach (var drawing in Drawings(model, screen, showsControls))
            {
                foreach (var (place, _) in drawing.Boxes)
                    AssertInside(place, screen, "A box");
                foreach (var text in drawing.Texts)
                {
                    AssertInside(text.Place, screen, text.Words);
                    var size = ScreenDrawing.Measure(text.Words, text.FontSize);
                    Assert.That(size.x, Is.LessThanOrEqualTo(text.Place.width + Tolerance), text.Words);
                    if (text.Words != "")
                        Assert.That(size.y, Is.LessThanOrEqualTo(text.Place.height + Tolerance), text.Words);
                }
            }
        }

        [Test]
        public void NoTextTouchesAnother(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(Sizes))] Vector2 screen,
            [Values] bool showsControls)
        {
            var texts = Drawings(model, screen, showsControls).SelectMany(drawing => drawing.Texts)
                .Where(text => text.Words != "").ToArray();
            for (var i = 0; i < texts.Length; i++)
            {
                for (var j = 0; j < i; j++)
                    Assert.That(Overlap(Ink(texts[i]), Ink(texts[j])), Is.False, $"{texts[i].Words} / {texts[j].Words}");
            }
        }

        [Test]
        public void NothingCoversAnythingElseOrTheShip(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(Sizes))] Vector2 screen,
            [Values] bool showsControls)
        {
            var layout = Layout(model, screen, showsControls);
            var pieces = layout.ModelTabs.Select((tab, i) => ($"tab {i + 1}", tab))
                .Append(("speed", layout.Speed)).Append(("speed limit", layout.SpeedLimitButton))
                .Append(("panel", layout.Panel)).Append(("ship", Ship(screen)))
                .Concat(Status(model, screen).Boxes.Select((box, i) => ($"status {i + 1}", box.place))).ToArray();
            for (var i = 0; i < pieces.Length; i++)
            {
                for (var j = 0; j < i; j++)
                    Assert.That(Overlap(pieces[i].Item2, pieces[j].Item2), Is.False, $"{pieces[i]} / {pieces[j]}");
            }
        }

        [Test]
        public void PanelIsInTheMiddleJustBelowTheSpeed(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(Sizes))] Vector2 screen,
            [Values] bool showsControls)
        {
            var layout = Layout(model, screen, showsControls);
            Assert.That(layout.Panel.center.x, Is.EqualTo(screen.x / 2f).Within(1f));
            Assert.That(layout.Panel.yMin - layout.Speed.yMax, Is.InRange(0f, 0.01f * screen.y));
            foreach (var text in layout.Drawing.Texts.Where(text => text.Place.yMin >= layout.Panel.yMin))
            {
                Assert.That(text.Place.xMin, Is.GreaterThanOrEqualTo(layout.Panel.xMin), text.Words);
                Assert.That(text.Place.xMax, Is.LessThanOrEqualTo(layout.Panel.xMax + Tolerance), text.Words);
                Assert.That(text.Place.yMax, Is.LessThanOrEqualTo(layout.Panel.yMax + Tolerance), text.Words);
            }
        }

        [Test]
        public void TextIsOnlySmallerWhereTheScreenIsNarrow(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(Sizes))] Vector2 screen)
        {
            var usual = screen.x > screen.y ? Mathf.RoundToInt(Tuning.ControlsTextHeight * screen.y) : 10;
            foreach (var drawing in Drawings(model, screen, showsControls: true))
                Assert.That(drawing.Texts.Min(text => text.FontSize), Is.GreaterThanOrEqualTo(usual));
        }

        // The Game view of the editor can be zoomed. It then cuts off its edges, and the game cannot know.
        [Test]
        public void EveryColumnStaysVisibleWhenTheGameViewIsZoomed(
            [ValueSource(nameof(Models))] FlightModel model, [Values] bool showsControls)
        {
            var screen = new Vector2(977f, 492f);
            foreach (var (place, _) in Drawings(model, screen, showsControls).SelectMany(drawing => drawing.Boxes))
            {
                Assert.That(place.xMin, Is.GreaterThanOrEqualTo(screen.x / 6f));
                Assert.That(place.xMax, Is.LessThanOrEqualTo(screen.x * 5f / 6f));
            }
        }

        [Test]
        public void ClickableAreasAreWhatIsDrawn(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(Sizes))] Vector2 screen,
            [Values] bool showsControls)
        {
            var layout = Layout(model, screen, showsControls);
            Assert.That(layout.ModelTabs.Count, Is.EqualTo(FlightModels.Offered.Count));
            for (var i = 0; i < layout.ModelTabs.Count; i++)
            {
                var shown = FlightModels.Offered[i];
                AssertDrawn(layout.Drawing, layout.ModelTabs[i], FlightModelLook.TabName(shown), shown == model);
            }
            AssertDrawn(layout.Drawing, layout.SpeedLimitButton, "Plafond 200 m/s : ON", false);
        }

        [Test]
        public void ActiveTabIsTallerAndNoTabMovesSideways(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(Sizes))] Vector2 screen)
        {
            var tabs = Layout(model, screen, true).ModelTabs;
            var active = FlightModels.PlaceOf(model);
            var others = Layout(model == FlightModel.Hover ? FlightModel.Rocket : FlightModel.Hover, screen, false).ModelTabs;
            for (var i = 0; i < tabs.Count; i++)
            {
                if (i != active)
                    Assert.That(tabs[active].height, Is.GreaterThan(tabs[i].height * 1.1f));
                Assert.That(tabs[i].xMin, Is.EqualTo(others[i].xMin));
                Assert.That(tabs[i].xMax, Is.EqualTo(others[i].xMax));
            }
        }

        [Test]
        public void SpeedLimitButtonStaysInPlaceWhateverItSays([ValueSource(nameof(Sizes))] Vector2 screen)
        {
            var on = Layout(FlightModel.Hover, screen, true, speedLimitOn: true, speed: 0f);
            var off = Layout(FlightModel.Hover, screen, true, speedLimitOn: false, speed: 345f);
            Assert.That(off.SpeedLimitButton, Is.EqualTo(on.SpeedLimitButton));
            AssertDrawn(off.Drawing, off.SpeedLimitButton, "Plafond 200 m/s : OFF", true);
        }

        [Test]
        public void PanelTellsTheModelHowItFliesAndItsControlsOnce([ValueSource(nameof(Models))] FlightModel model)
        {
            var words = Words(model, showsControls: true);
            Assert.That(words, Has.Exactly(1).EqualTo(FlightModelLook.Title(model)));
            Assert.That(words, Has.Exactly(1).EqualTo(FlightModelLook.Subtitle(model)));
            foreach (var control in FlightModelLook.Controls(model))
                Assert.That(control.Texts, Is.SubsetOf(words));
        }

        [Test]
        public void WithoutThePanelTheMiddleIsFreeAndTheKeysAreStillTold(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(Sizes))] Vector2 screen)
        {
            var words = Words(model, showsControls: false);
            Assert.That(words, Has.Exactly(1).EqualTo(FlightModelLook.Subtitle(model)));
            Assert.That(words, Has.Exactly(1).EqualTo("Tab / croix ← → : mode     H / croix ↓ : commandes"));
            Assert.That(words, Has.Exactly(1).EqualTo("Échap : libérer la souris"));
            Assert.That(Layout(model, screen, false).Drawing.Boxes.Max(box => box.place.yMax), Is.LessThan(0.22f * screen.y));
            Assert.That(Top(supersonic: false), Is.GreaterThan(0.9f * screen.y));
            // Its line comes above the others.
            Assert.That(Top(supersonic: true), Is.GreaterThan(0.87f * screen.y));

            float Top(bool supersonic) => Status(model, screen, supersonic).Boxes.Min(box => box.place.yMin);
        }

        // A captured mouse has no pointer to click with.
        [Test]
        public void EveryControlWithAClickTellsHowToFreeTheMouse([ValueSource(nameof(Models))] FlightModel model)
        {
            var clicks = Words(model, showsControls: true).Where(text => text.Contains("clic")).ToArray();
            Assert.That(clicks, Has.Length.EqualTo(2));
            Assert.That(clicks, Has.All.Contains("Échap + clic"));
        }

        [TestCase(FlightModel.Hover)]
        [TestCase(FlightModel.Rocket, "Pousser / freiner", "Rouler", "Flip 360° (stick gauche)", "Dash (stick gauche)")]
        [TestCase(FlightModel.GripDrift, "Pousser", "Drift", "Drift + frein", "Virer aussi", "Dash (stick gauche)")]
        public void ControlsThatDifferFromActuelStandOut(FlightModel model, params string[] different)
        {
            var actions = FlightModelLook.Controls(model).Select(control => control.Action).ToArray();
            var layout = Layout(model, new Vector2(1920f, 1080f), true);
            Assert.That(
                layout.Drawing.Texts.Where(text => text.Color == ScreenDrawing.Accent && actions.Contains(text.Words))
                    .Select(text => text.Words),
                Is.EqualTo(different));
            Assert.That(Words(model, true).Contains(FlightModelLook.DifferenceNote), Is.EqualTo(different.Length > 0));
        }

        [Test]
        public void CutEnginesAndADriftStandOut()
        {
            Assert.That(StandingOut(true, false), Is.Empty);
            Assert.That(StandingOut(false, null), Is.EqualTo(new[] { "Moteurs OFF" }));
            Assert.That(StandingOut(true, true), Is.EqualTo(new[] { "Drift ON" }));

            static IEnumerable<string> StandingOut(bool enginesOn, bool? drifting) =>
                FlightStatus.Draw(new Vector2(1920f, 1080f), enginesOn, 0f, drifting, false, Tuning).Texts
                    .Where(text => text.Color == ScreenDrawing.OnAccent).Select(text => text.Words);
        }

        private static FlightComparisonLayout Layout(
            FlightModel model, Vector2 screen, bool showsControls, bool speedLimitOn = true, float speed = 200f) =>
            Shows(new FlightComparisonLayout(
                screen, Tuning, model, speedLimitOn, 200f, showsControls, mouseCaptured: true), speed);

        private static FlightComparisonLayout Shows(FlightComparisonLayout layout, float speed)
        {
            layout.ShowSpeed(speed, 345f);
            return layout;
        }

        internal static ScreenDrawing Status(FlightModel model, Vector2 screen, bool supersonic = true) =>
            FlightStatus.Draw(
                screen, false, 1.98f, model == FlightModel.GripDrift ? true : (bool?)null, supersonic, Tuning);

        private static IEnumerable<ScreenDrawing> Drawings(FlightModel model, Vector2 screen, bool showsControls) =>
            new[] { Layout(model, screen, showsControls).Drawing, Status(model, screen) };

        private static string[] Words(FlightModel model, bool showsControls) =>
            Layout(model, new Vector2(1920f, 1080f), showsControls).Drawing.Texts.Select(text => text.Words).ToArray();

        /// <summary>Where a level Ship is in the picture. The camera shows the same height in any window.</summary>
        internal static Rect Ship(Vector2 screen) => Rect.MinMaxRect(
            screen.x / 2f - 0.11f * screen.y, 0.52f * screen.y, screen.x / 2f + 0.11f * screen.y, 0.68f * screen.y);

        /// <summary>The part of its place that a text really covers.</summary>
        internal static Rect Ink(ScreenDrawing.Text text)
        {
            var size = ScreenDrawing.Measure(text.Words, text.FontSize);
            var left = text.Anchor switch
            {
                TextAnchor.MiddleLeft => text.Place.x,
                TextAnchor.MiddleRight => text.Place.xMax - size.x,
                _ => text.Place.center.x - size.x / 2f,
            };
            return new Rect(left, text.Place.center.y - size.y / 2f, size.x, size.y);
        }

        internal static bool Overlap(Rect one, Rect other) =>
            Mathf.Min(one.xMax, other.xMax) - Mathf.Max(one.xMin, other.xMin) > Tolerance
            && Mathf.Min(one.yMax, other.yMax) - Mathf.Max(one.yMin, other.yMin) > Tolerance;

        internal static void AssertInside(Rect place, Vector2 screen, string what)
        {
            Assert.That(place.xMin, Is.GreaterThanOrEqualTo(0f), what);
            Assert.That(place.yMin, Is.GreaterThanOrEqualTo(0f), what);
            Assert.That(place.xMax, Is.LessThanOrEqualTo(screen.x), what);
            Assert.That(place.yMax, Is.LessThanOrEqualTo(screen.y), what);
        }

        private static void AssertDrawn(ScreenDrawing drawing, Rect place, string words, bool standsOut)
        {
            var box = drawing.Boxes.Single(candidate => candidate.place == place);
            Assert.That(box.color, Is.EqualTo(standsOut ? ScreenDrawing.Accent : ScreenDrawing.ButtonColor), words);
            Assert.That(drawing.Texts.Single(text => text.Place == place).Words, Is.EqualTo(words));
        }
    }
}
