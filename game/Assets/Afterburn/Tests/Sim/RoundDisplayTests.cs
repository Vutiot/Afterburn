using System.Linq;
using Afterburn.Client;
using Afterburn.Net;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;

namespace Afterburn.Sim.Tests
{
    public sealed class RoundDisplayTests
    {
        private static readonly Vector2[] Sizes =
        {
            new Vector2(640f, 360f), new Vector2(1280f, 720f), new Vector2(1920f, 1080f), new Vector2(3440f, 1440f),
            new Vector2(600f, 800f), new Vector2(400f, 900f),
        };

        private static readonly int[] Teams = { 0, 1, 1 };

        [Test]
        public void ScoreAndHullAreEasyToRead()
        {
            Assert.That(RoundDisplay.DescribeScore(new[] { 2, 1 }), Is.EqualTo("Orange 2 - 1 Bleu"));
            Assert.That(RoundDisplay.DescribeHull(1f), Is.EqualTo("Coque 100 %"));
            Assert.That(RoundDisplay.DescribeHull(0.001f), Is.EqualTo("Coque 1 %"));
            Assert.That(RoundDisplay.DescribeHull(0f), Is.EqualTo("Coque 0 %"));
        }

        [Test]
        public void EveryPlayerReadsWhatToDo()
        {
            var round = new RoundView { Score = new[] { 0, 0 } };
            Assert.That(Goal(0), Does.StartWith("Trouve"));
            round.Found = true;
            Assert.That(Goal(0), Does.StartWith("Marchandise libre"));
            round.Carrier = 1;
            Assert.That(Goal(0), Does.StartWith("Rattrape"));
            Assert.That(Goal(1), Does.StartWith("Livre-la"));
            Assert.That(Goal(2), Does.StartWith("Protège"));
            round.Phase = RoundPhase.Delivered;
            Assert.That(Goal(0), Is.Null);

            string Goal(int player) => RoundDisplay.DescribeGoal(round, player, Teams);
        }

        [Test]
        public void WinnerAndLoserReadTheirOwnResult()
        {
            var round = new RoundView { Phase = RoundPhase.Delivered, LastWinner = 1, PauseSecondsLeft = 2.1f };
            Assert.That(Event(1)[0], Is.EqualTo("Manche gagnée !"));
            Assert.That(Event(0), Is.EqualTo(new[] { "Manche perdue", "La suivante dans 3 s" }));
            round.Phase = RoundPhase.MatchOver;
            Assert.That(Event(1)[0], Is.EqualTo("VICTOIRE !"));
            Assert.That(Event(0)[0], Is.EqualTo("DÉFAITE"));
            round.Phase = RoundPhase.Hunt;
            Assert.That(Event(0), Is.Empty);
            var destroyed = new ShipState { Hull = 0f, ReturnSecondsLeft = 2.5f };
            Assert.That(RoundDisplay.DescribeEvent(round, destroyed, 0, true),
                Is.EqualTo(new[] { "Détruit ! Retour dans 3 s" }));

            string[] Event(int team) => RoundDisplay.DescribeEvent(round, new ShipState { Hull = 1f }, team, team == 0);
        }

        [Test]
        public void MarkersNeverHideEachOtherOrTheTexts([ValueSource(nameof(Sizes))] Vector2 screen)
        {
            var tuning = FlightWorld.Tuning.Display;
            var label = new MultiplayerLayout(screen, tuning, false, SessionState.Playing, true, null, "", null).Label;
            var texts = RoundDisplay.Draw(
                    screen, new[] { "Marchandise libre : prends-la !", "Coque 100 %", "Orange 2 - 1 Bleu" },
                    new string[0], label.yMin, true, tuning).Boxes
                .Concat(new FlightComparisonLayout(screen, tuning, FlightModel.GripDrift, true, 220f, false, true).Drawing.Boxes)
                .Concat(ArenaChoice.Draw(screen, 0, tuning).drawing.Boxes)
                .Concat(ScreenLayoutTests.Status(FlightModel.GripDrift, screen).Boxes).Select(box => box.place).ToArray();
            var tries = 0;
            for (var x = 0.03f; x < 1f; x += 0.188f)
            {
                for (var y = 0.03f; y < 1f; y += 0.018f)
                {
                    var place = new Vector2(x, y);
                    // A little lower or not at all.
                    var other = place + Vector2.down * (tuning.ControlsTextHeight * 0.7f * (++tries % 3));
                    var boxes = PlayerMarkers.Draw(screen, new[]
                    {
                        (place, "Livraison 1250 m", Color.white), (other, "Marchandise 1250 m", Color.white),
                    }, tuning.ControlsTextHeight).Boxes.Select(box => box.place).ToArray();
                    Assert.That(ScreenLayoutTests.Overlap(boxes[0], boxes[1]), Is.False, $"{place}");
                    foreach (var box in boxes)
                    {
                        ScreenLayoutTests.AssertInside(box, screen, $"{place}");
                        Assert.That(texts.Any(text => ScreenLayoutTests.Overlap(text, box)), Is.False, $"{place}: {box}");
                    }
                }
            }
        }

        [Test]
        public void NothingCoversAnythingElse([ValueSource(nameof(Sizes))] Vector2 screen)
        {
            var tuning = FlightWorld.Tuning.Display;
            var label = new MultiplayerLayout(screen, tuning, false, SessionState.Playing, true, null, "", null).Label;
            var drawing = RoundDisplay.Draw(
                screen, new[] { "Marchandise libre : prends-la !", "Coque 100 %", "Orange 2 - 1 Bleu" },
                new[] { "Manche gagnée !", "L'hôte peut lancer la revanche" }, label.yMin, true, tuning);
            foreach (var text in drawing.Texts)
            {
                ScreenLayoutTests.AssertInside(text.Place, screen, text.Words);
                Assert.That(ScreenDrawing.Measure(text.Words, text.FontSize).x,
                    Is.LessThanOrEqualTo(text.Place.width + 0.01f), text.Words);
            }
            var others = ArenaChoice.Draw(screen, 0, tuning).drawing.Boxes
                .Concat(ScreenLayoutTests.Status(FlightModel.GripDrift, screen).Boxes).Select(box => box.place)
                .Append(label).ToArray();
            var places = drawing.Boxes.Select(box => box.place).ToArray();
            for (var i = 0; i < places.Length; i++)
            {
                Assert.That(others.Any(other => ScreenLayoutTests.Overlap(places[i], other)), Is.False, $"Box {i}");
                Assert.That(places.Take(i).Any(other => ScreenLayoutTests.Overlap(places[i], other)), Is.False, $"Box {i}");
            }
            foreach (var place in places.Take(3))
                Assert.That(ScreenLayoutTests.Overlap(place, ScreenLayoutTests.Ship(screen)), Is.False);
        }
    }
}
