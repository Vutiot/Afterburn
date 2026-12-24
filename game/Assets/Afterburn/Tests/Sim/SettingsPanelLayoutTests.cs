using System.Collections.Generic;
using System.Linq;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;

namespace Afterburn.Sim.Tests
{
    /// <summary>The settings panel has to be readable and reachable, and must not cover anything else.</summary>
    public sealed class SettingsPanelLayoutTests
    {
        private static readonly Vector2[] WideSizes =
        {
            new Vector2(977f, 492f), new Vector2(1280f, 720f), new Vector2(1920f, 1080f), new Vector2(2560f, 1440f),
            new Vector2(3440f, 1440f),
        };

        // The small ones may use smaller text.
        private static readonly Vector2[] Sizes = WideSizes
            .Concat(new[] { new Vector2(640f, 360f), new Vector2(600f, 800f), new Vector2(400f, 900f) }).ToArray();

        /// <summary>With the longest values, some of them changed.</summary>
        private static readonly FlightSettings Settings = FlightModels.Offered.Aggregate(FlightSettings.None, (settings, model) =>
            settings.With(model, FlightSetting.DashSpeed, 220f).With(model, FlightSetting.Acceleration, 9999f)
                .With(model, FlightSetting.TurnSensitivity, 200f).With(model, FlightSetting.Gravity, 100f));

        private static IEnumerable<FlightModel> Models => FlightModels.Offered;

        [Test]
        public void EveryTextFitsItsPlaceInsideTheScreenAndTouchesNoOther(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(Sizes))] Vector2 screen,
            [Values] bool open, [Values] bool copied)
        {
            var own = Layout(model, screen, open, copied).Drawing;
            foreach (var (place, _) in own.Boxes)
                ScreenLayoutTests.AssertInside(place, screen, "A box");
            foreach (var text in own.Texts)
            {
                ScreenLayoutTests.AssertInside(text.Place, screen, text.Words);
                var size = ScreenDrawing.Measure(text.Words, text.FontSize);
                Assert.That(size.x, Is.LessThanOrEqualTo(text.Place.width + 0.01f), text.Words);
                Assert.That(size.y, Is.LessThanOrEqualTo(text.Place.height + 0.01f), text.Words);
            }

            var texts = own.Texts.Concat(Above(model, screen, !open).Drawing.Texts)
                .Concat(ScreenLayoutTests.Status(model, screen).Texts).Where(text => text.Words != "").ToArray();
            for (var i = 0; i < texts.Length; i++)
            {
                for (var j = 0; j < i; j++)
                {
                    Assert.That(ScreenLayoutTests.Overlap(ScreenLayoutTests.Ink(texts[i]), ScreenLayoutTests.Ink(texts[j])),
                        Is.False, $"{texts[i].Words} / {texts[j].Words}");
                }
            }
        }

        [Test]
        public void ItCoversNothingElse(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(Sizes))] Vector2 screen, [Values] bool open)
        {
            var layout = Layout(model, screen, open);
            var above = Above(model, screen, !open);
            var others = above.ModelTabs.Append(above.Speed).Append(above.SpeedLimitButton).Append(above.Panel)
                .Concat(ScreenLayoutTests.Status(model, screen).Boxes.Select(box => box.place)).ToList();
            // A narrow window has no room for the panel beside the Ship.
            if (screen.x > screen.y)
                others.Add(ScreenLayoutTests.Ship(screen));
            foreach (var other in others)
            {
                Assert.That(ScreenLayoutTests.Overlap(layout.Button, other), Is.False, $"The button covers {other}.");
                Assert.That(ScreenLayoutTests.Overlap(layout.Panel, other), Is.False, $"The panel covers {other}.");
            }
            Assert.That(ScreenLayoutTests.Overlap(layout.Panel, layout.Button), Is.False);
            Assert.That(layout.Panel.size == Vector2.zero, Is.EqualTo(!open));
        }

        [Test]
        public void TextIsNotSmallerThanTheOthersOnAWideScreen(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(WideSizes))] Vector2 screen)
        {
            var usual = Mathf.RoundToInt(FlightWorld.Tuning.Display.ControlsTextHeight * screen.y);
            Assert.That(Layout(model, screen).Drawing.Texts.Min(text => text.FontSize), Is.GreaterThanOrEqualTo(usual));
        }

        // As in ScreenLayoutTests: a zoomed Game view cuts off its edges.
        [Test]
        public void EverythingStaysVisibleWhenTheGameViewIsZoomed([ValueSource(nameof(Models))] FlightModel model)
        {
            var screen = new Vector2(977f, 492f);
            foreach (var (place, _) in Layout(model, screen).Drawing.Boxes)
            {
                Assert.That(place.xMin, Is.GreaterThanOrEqualTo(screen.x / 6f));
                Assert.That(place.xMax, Is.LessThanOrEqualTo(screen.x * 5f / 6f));
            }
        }

        [Test]
        public void EverythingInThePanelIsInsideIt(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(Sizes))] Vector2 screen)
        {
            var layout = Layout(model, screen);
            var parts = layout.Drawing.Boxes.Select(box => box.place).Concat(layout.Drawing.Texts.Select(text => text.Place))
                .Where(place => place != layout.Button);
            foreach (var part in parts)
            {
                Assert.That(part.xMin, Is.GreaterThanOrEqualTo(layout.Panel.xMin));
                Assert.That(part.yMin, Is.GreaterThanOrEqualTo(layout.Panel.yMin));
                Assert.That(part.xMax, Is.LessThanOrEqualTo(layout.Panel.xMax + 0.01f));
                Assert.That(part.yMax, Is.LessThanOrEqualTo(layout.Panel.yMax + 0.01f));
            }
            var clickable = layout.Tracks.Values.Append(layout.ResetButton).Append(layout.CopyButton).ToArray();
            for (var i = 0; i < clickable.Length; i++)
            {
                for (var j = 0; j < i; j++)
                    Assert.That(ScreenLayoutTests.Overlap(clickable[i], clickable[j]), Is.False);
            }
        }

        [Test]
        public void MouseReachesEveryValueOfEverySlider(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(Sizes))] Vector2 screen)
        {
            var layout = Layout(model, screen);
            foreach (var (setting, track) in layout.Tracks)
            {
                var slider = FlightSliders.Of(model, setting);
                for (var value = slider.Least; value <= slider.Most; value = Next(slider, value))
                {
                    Assert.That(layout.ValueAt(setting, layout.PlaceOf(setting, value)), Is.EqualTo(value), setting.ToString());
                    Assert.That(track.Contains(new Vector2(layout.PlaceOf(setting, value), track.center.y)), Is.True);
                    if (value == slider.Most)
                        break;
                }
                Assert.That(layout.ValueAt(setting, -1000f), Is.EqualTo(slider.Least));
                Assert.That(layout.ValueAt(setting, 1e5f), Is.EqualTo(slider.Most));
            }

            static float Next(FlightSlider slider, float value)
            {
                var next = value;
                for (var ahead = value + 1f; next == value; ahead += 1f)
                    next = slider.Fit(ahead);
                return next;
            }
        }

        [Test]
        public void SliderWithoutAUseSaysSoAndCannotBeTaken([ValueSource(nameof(Models))] FlightModel model)
        {
            var layout = Layout(model, new Vector2(1920f, 1080f));
            var words = layout.Drawing.Texts.Select(text => text.Words).ToArray();
            foreach (var setting in FlightSliders.All)
                Assert.That(words, Has.Exactly(1).EqualTo(SettingsLook.Name(setting)));
            var used = model == FlightModel.GripDrift;
            Assert.That(layout.Tracks.ContainsKey(FlightSetting.DriftSensitivity), Is.EqualTo(used));
            Assert.That(words.Count(text => text == "non utilisé"), Is.EqualTo(used ? 0 : 1));
            Assert.That(layout.Tracks.Count, Is.EqualTo(used ? 7 : 6));
        }

        [Test]
        public void ChangedValuesStandOut()
        {
            var layout = Layout(FlightModel.GripDrift, new Vector2(1920f, 1080f));
            Assert.That(
                layout.Drawing.Texts.Where(text => text.Color == ScreenDrawing.Accent).Select(text => text.Words),
                Is.EqualTo(new[] { "220 m/s", "350 m/s²", "200 %", "100 m/s²" }));
        }

        [Test]
        public void SettingThatTheGameLeavesOutSaysSo(
            [ValueSource(nameof(Models))] FlightModel model, [ValueSource(nameof(Sizes))] Vector2 screen)
        {
            var drawing = Layout(model, screen, leftOut: Settings).Drawing;
            var original = FlightWorld.Tuning.Dash.Speed;
            Assert.That(drawing.Texts.Select(text => text.Words), Has.Exactly(1).EqualTo($"Impossible, reste à {original} m/s"));
            Assert.That(drawing.Texts.Select(text => text.Words), Has.Exactly(1).EqualTo("220 m/s"));
            foreach (var text in drawing.Texts)
                Assert.That(ScreenDrawing.Measure(text.Words, text.FontSize).x, Is.LessThanOrEqualTo(text.Place.width + 0.01f), text.Words);
        }

        [Test]
        public void PanelStaysInPlaceWhenTheModelChanges([ValueSource(nameof(Sizes))] Vector2 screen)
        {
            var panels = Models.Select(model => Layout(model, screen)).ToArray();
            foreach (var other in panels)
            {
                Assert.That(other.Panel, Is.EqualTo(panels[0].Panel));
                Assert.That(other.Button, Is.EqualTo(panels[0].Button));
                Assert.That(other.Tracks[FlightSetting.Gravity], Is.EqualTo(panels[0].Tracks[FlightSetting.Gravity]));
            }
        }

        private static SettingsPanelLayout Layout(
            FlightModel model, Vector2 screen, bool open = true, bool copied = false, FlightSettings leftOut = null) =>
            new SettingsPanelLayout(
                Above(model, screen, !open), FlightWorld.Tuning.Display, open, model, Settings, FlightWorld.Tuning,
                leftOut ?? FlightSettings.None, copied);

        /// <summary>An open panel hides the list of controls and frees the mouse.</summary>
        private static FlightComparisonLayout Above(FlightModel model, Vector2 screen, bool showsControls)
        {
            var above = new FlightComparisonLayout(
                screen, FlightWorld.Tuning.Display, model, true, 370f, showsControls, mouseCaptured: showsControls);
            above.ShowSpeed(200f, 345f);
            return above;
        }
    }
}
