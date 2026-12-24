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

        private static readonly string[] Column =
        {
            "Marchandise libre : prends-la !", "Champ de force prêt   (X / G)", "Grappin prêt   (Y / V)", "Coque 100 %",
            "Orange 2 - 1 Bleu",
        };

        [Test]
        public void ScoreAndHullAreEasyToRead()
        {
            Assert.That(RoundDisplay.DescribeScore(new[] { 2, 1 }), Is.EqualTo("Orange 2 - 1 Bleu"));
            Assert.That(RoundDisplay.DescribeHull(1f), Is.EqualTo("Coque 100 %"));
            Assert.That(RoundDisplay.DescribeHull(0.001f), Is.EqualTo("Coque 1 %"));
            Assert.That(RoundDisplay.DescribeHull(0f), Is.EqualTo("Coque 0 %"));
            Assert.That(RoundDisplay.DescribePower("Grappin", "Y / V", 0f), Is.EqualTo("Grappin prêt   (Y / V)"));
            Assert.That(RoundDisplay.DescribePower("Grappin", "Y / V", 2.1f), Is.EqualTo("Grappin dans 3 s"));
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
        public void EveryoneReadsWhoTookOrLostTheCargo()
        {
            var free = new RoundView { Found = true };
            var taken = new RoundView { Found = true, Carrier = 1 };
            Assert.That(News(free, taken, 1), Is.EqualTo("Tu as la marchandise !"));
            Assert.That(News(free, taken, 0), Is.EqualTo("Bleu a la marchandise !"));
            Assert.That(News(taken, free, 0), Is.EqualTo("La marchandise est libre !"));
            Assert.That(News(taken, taken, 0), Is.Null);
            Assert.That(News(null, taken, 0), Is.Null);
            Assert.That(News(taken, new RoundView { Phase = RoundPhase.Delivered }, 0), Is.Null);

            string News(RoundView before, RoundView now, int player) =>
                RoundDisplay.DescribeNews(before, now, player, Teams);
        }

        [Test]
        public void ArrowPointsToWhatIsOutsideThePicture()
        {
            Assert.That(PlayerMarkers.Towards(new Vector2(0.03f, 0.4f), "A"), Is.EqualTo("← A"));
            Assert.That(PlayerMarkers.Towards(new Vector2(0.97f, 0.4f), "A"), Is.EqualTo("A →"));
            Assert.That(PlayerMarkers.Towards(new Vector2(0.4f, 0.97f), "A"), Is.EqualTo("↑ A"));
            Assert.That(PlayerMarkers.Towards(new Vector2(0.4f, 0.03f), "A"), Is.EqualTo("↓ A"));
        }

        [Test]
        public void HiddenCargoIsOnlyInSightWithoutAWallInBetween()
        {
            using var world = new FlightWorld(inTestRoom: true);
            var physics = world.Ship.gameObject.scene.GetPhysicsScene();
            var place = new Vector3(-210f, 100f, 0f);
            // The Ship itself may be in the way.
            world.Throw(place + Vector3.up * 20f, Quaternion.identity, Vector3.zero);
            Physics.SyncTransforms();
            Assert.That(CargoView.IsInSight(physics, place + Vector3.up * 40f, place, 250f), Is.True);
            Assert.That(CargoView.IsInSight(physics, place + Vector3.up * 40f, place, 30f), Is.False);
            Assert.That(CargoView.IsInSight(physics, new Vector3(-300f, 100f, 0f), place, 250f), Is.False);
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
                    screen, Column,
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
                    var other = place + Vector2.down * (tuning.TextHeight * 0.7f * (++tries % 3));
                    var boxes = PlayerMarkers.Draw(screen, new[]
                    {
                        (place, "Livraison 1250 m", Color.white), (other, "Marchandise 1250 m", Color.white),
                    }, tuning.TextHeight).Boxes.Select(box => box.place).ToArray();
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
                screen, Column,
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
            foreach (var place in places.Take(Column.Length))
                Assert.That(ScreenLayoutTests.Overlap(place, ScreenLayoutTests.Ship(screen)), Is.False);
        }
    }
}
