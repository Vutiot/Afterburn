using System;
using System.Numerics;
using NUnit.Framework;

namespace Afterburn.Rules.Tests
{
    public sealed class KeptSpeedRulesTests
    {
        private const float Tolerance = 0.001f;
        private const float MaxSpeed = 80f;
        private const float TickSeconds = 0.01f;

        /// <summary>What the flight model leaves of 200 when nothing is kept.</summary>
        private const float Faded = 196f;

        private static KeptSpeedTuning Sensible() => new KeptSpeedTuning { LettingGo = 100f, Turning = 0.2f };

        [TestCase(1f, 1f, 200f)]
        [TestCase(0.5f, 1f, 199.5f)]
        [TestCase(0f, 1f, 199f)]
        // Against the movement, the flight model brakes as it always does.
        [TestCase(-0.5f, 1f, 197.5f)]
        [TestCase(-1f, 1f, Faded)]
        // Half of what is kept is half of the way between the two.
        [TestCase(1f, 0.5f, 198f)]
        [TestCase(0f, 0.5f, 197.5f)]
        [TestCase(1f, 0f, Faded)]
        [TestCase(0f, 0f, Faded)]
        public void PushingKeepsTheSpeedAndLettingGoLosesIt(float push, float kept, float expected) =>
            Assert.That(After(200f, Faded, push, kept).Length(), Is.EqualTo(expected).Within(Tolerance));

        [Test]
        public void NothingIsKeptUpToTheMaximumSpeed([Values(0f, 40f, 80f, 80.005f)] float speed) =>
            Assert.That(Correction(Vector3.UnitZ * speed, Vector3.UnitZ * speed * 0.9f, 1f, 1f), Is.EqualTo(Vector3.Zero));

        [Test]
        public void SpeedIsNotLostBelowTheMaximum() =>
            Assert.That(After(80.5f, 75f, 0f, 1f).Length(), Is.EqualTo(MaxSpeed).Within(Tolerance));

        // The rest of the 200 is from a fall. Below what the flight model leaves, there is nothing to give back.
        [TestCase(198f, 198f)]
        [TestCase(150f, Faded)]
        [TestCase(80f, Faded)]
        [TestCase(0f, Faded)]
        public void OnlyTheSpeedOfADashIsKept(float dashSpeedLeft, float expected) =>
            Assert.That(
                Faded + Correction(Vector3.UnitZ * 200f, Vector3.UnitZ * Faded, 1f, 1f, dashSpeedLeft).Length(),
                Is.EqualTo(expected).Within(Tolerance));

        [Test]
        public void SharpTurnCostsFourTimesAsMuchAsOneHalfAsSharp()
        {
            var gentle = 200f - AfterATurn(0.5f);
            var sharp = 200f - AfterATurn(1f);
            Assert.That(sharp, Is.EqualTo(0.2f * 200f * TickSeconds).Within(0.005f));
            Assert.That(sharp / gentle, Is.EqualTo(4f).Within(0.05f));
        }

        [Test]
        public void DirectionIsTheOneOfTheFlightModel()
        {
            var next = new Vector3(30f, -20f, 180f);
            var after = next + Correction(new Vector3(0f, 0f, 200f), next, 1f, 1f);
            Assert.That(Vector3.Distance(Vector3.Normalize(after), Vector3.Normalize(next)), Is.LessThan(Tolerance));
        }

        /// <summary>Otherwise it would stop a fall sooner than the flight model does.</summary>
        [Test]
        public void NoSpeedIsTakenAwayWhateverThePlayerDoes(
            [Values(-1f, -0.3f, 0f, 1f)] float push, [Values(0f, 0.5f, 1f)] float kept, [Values(0f, 60f, 180f)] float turned)
        {
            var next = Turned(turned) * 199.9f;
            var change = Correction(Vector3.UnitZ * 200f, next, push, kept);
            Assert.That((next + change).Length(), Is.InRange(199.9f - Tolerance, 200f + Tolerance));
        }

        [Test]
        public void ShipStoppedWithinATickHasNothingToKeep() =>
            Assert.That(Correction(Vector3.UnitZ * 200f, Vector3.Zero, 1f, 1f), Is.EqualTo(Vector3.Zero));

        private static readonly Action<KeptSpeedTuning>[] Mistakes =
        {
            tuning => tuning.LettingGo = 0f,
            tuning => tuning.LettingGo = float.NaN,
            tuning => tuning.Turning = -0.1f,
            tuning => tuning.Turning = float.PositiveInfinity,
        };

        [Test]
        public void ValuesThatBreakTheRuleAreExplained([Range(0, 3)] int mistake)
        {
            var tuning = Sensible();
            Assert.That(tuning.FindProblem(), Is.Null);
            Mistakes[mistake](tuning);
            Assert.That(tuning.FindProblem(), Is.Not.Null.And.Not.Empty);
        }

        private static float AfterATurn(float radiansPerSecond) =>
            (Turned(radiansPerSecond * TickSeconds * 180f / MathF.PI) * 100f
                + Correction(Vector3.UnitZ * 200f, Turned(radiansPerSecond * TickSeconds * 180f / MathF.PI) * 100f, 1f, 1f))
                .Length();

        private static Vector3 Turned(float degrees) =>
            new Vector3(MathF.Sin(degrees * MathF.PI / 180f), 0f, MathF.Cos(degrees * MathF.PI / 180f));

        private static Vector3 After(float speed, float faded, float push, float kept) =>
            Vector3.UnitZ * faded + Correction(Vector3.UnitZ * speed, Vector3.UnitZ * faded, push, kept);

        private static Vector3 Correction(
            Vector3 velocity, Vector3 next, float push, float kept, float dashSpeedLeft = float.PositiveInfinity) =>
            KeptSpeed.Correction(velocity, next, push, kept, dashSpeedLeft, MaxSpeed, Sensible(), TickSeconds);
    }
}
