using System;
using NUnit.Framework;

namespace Afterburn.Rules.Tests
{
    public sealed class SupersonicTests
    {
        private const int HoldTicks = 100;
        private GameTuningData tuning;
        private MatchState match;

        [SetUp]
        public void Create()
        {
            tuning = new GameTuningData { TicksPerSecond = 100, Supersonic = Sensible() };
            match = new MatchState(2, tuning, FlightModels.Reference);
        }

        private static SupersonicTuning Sensible() => new SupersonicTuning { From = 165f, Until = 155f, HoldSeconds = 1f };

        [Test]
        public void ItStartsAtItsSpeedAndNotBefore()
        {
            Assert.That(match.IsSupersonic(0), Is.False);
            Assert.That(After(160f), Is.False, "Between the two speeds, it only holds.");
            Assert.That(After(164.9f), Is.False);
            Assert.That(After(165f), Is.True);
            Assert.That(match.IsSupersonic(1), Is.False, "The other player is slow.");
        }

        [Test]
        public void ItLastsForAsLongAsTheSpeedDoes()
        {
            for (var tick = 0; tick < 5 * HoldTicks; tick++)
                Assert.That(After(170f), Is.True);
        }

        [Test]
        public void ItHoldsForASecondBetweenTheTwoSpeeds()
        {
            After(200f);
            for (var tick = 1; tick < HoldTicks; tick++)
                Assert.That(After(155f), Is.True, $"Tick {tick}.");
            Assert.That(After(155f), Is.False);
            Assert.That(After(164f), Is.False, "It has to reach the first speed again.");
        }

        [Test]
        public void SpeedThatComesBackGivesTheWholeSecondAgain()
        {
            After(200f);
            for (var tick = 1; tick < HoldTicks; tick++)
                After(160f);
            After(165f);
            for (var tick = 1; tick < HoldTicks; tick++)
                Assert.That(After(160f), Is.True, $"Tick {tick}.");
        }

        [Test]
        public void ItEndsAtOnceBelowTheSecondSpeed()
        {
            After(200f);
            Assert.That(After(154.9f), Is.False);
        }

        [Test]
        public void ItNeedsNoTimeToHold()
        {
            tuning.Supersonic.HoldSeconds = 0f;
            Assert.That(After(165f), Is.True);
            Assert.That(After(160f), Is.False);
        }

        private static readonly Action<SupersonicTuning>[] Mistakes =
        {
            tuning => tuning.Until = 0f,
            tuning => tuning.Until = 170f,
            tuning => tuning.From = float.PositiveInfinity,
            tuning => tuning.From = float.NaN,
            tuning => tuning.HoldSeconds = -1f,
            tuning => tuning.HoldSeconds = float.NaN,
        };

        [Test]
        public void ValuesThatBreakTheRuleAreExplained([Range(0, 5)] int mistake)
        {
            var values = Sensible();
            Assert.That(values.FindProblem(), Is.Null);
            Mistakes[mistake](values);
            Assert.That(values.FindProblem(), Is.Not.Null.And.Not.Empty);
        }

        [TestCase(-1f, 1f, 1f)]
        [TestCase(1f, float.NaN, 1f)]
        [TestCase(1f, 1f, -1f)]
        [TestCase(1f, 1f, float.PositiveInfinity)]
        public void SignsThatCannotBeShownAreExplained(float seconds, float width, float fieldOfView)
        {
            Assert.That(new SupersonicEffectTuning().FindProblem(), Is.Null);
            var effect = new SupersonicEffectTuning { TrailSeconds = seconds, TrailWidth = width, FieldOfView = fieldOfView };
            Assert.That(effect.FindProblem(), Is.Not.Null.And.Not.Empty);
        }

        private bool After(float speed)
        {
            match.UpdateSupersonic(0, speed);
            match.EndTick();
            return match.IsSupersonic(0);
        }
    }
}
