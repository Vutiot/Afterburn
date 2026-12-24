using System;
using System.Numerics;
using NUnit.Framework;

namespace Afterburn.Rules.Tests
{
    public sealed class FlipTests
    {
        private const float LeastSteering = 0.25f;

        // The heights of the nose and of the right wing after a quarter of the turn.
        [TestCase(0f, 1f, -1f, 0f)]
        [TestCase(0f, -1f, 1f, 0f)]
        [TestCase(1f, 0f, 0f, -1f)]
        [TestCase(-1f, 0f, 0f, 1f)]
        // Without a direction it goes to the front, and between two the stronger one counts.
        [TestCase(0f, 0f, -1f, 0f)]
        [TestCase(0.2f, -0.2f, -1f, 0f)]
        [TestCase(0.8f, -0.5f, 0f, -1f)]
        [TestCase(0.5f, -0.8f, 1f, 0f)]
        // W, with A or D. A player also holds W just to push.
        [TestCase(1f, 1f, 0f, -1f)]
        [TestCase(-1f, 1f, 0f, 1f)]
        public void StickChoosesTheDirection(float side, float front, float nose, float wing)
        {
            var flip = new Flip(new ShipInput(new Vector3(side, 0f, front)), Quaternion.Identity, LeastSteering);
            // It starts softly, so a quarter of the turn needs more than a quarter of the time.
            var quarter = flip.At(0.3263518f);
            Assert.That(Vector3.Transform(Vector3.UnitZ, quarter).Y, Is.EqualTo(nose).Within(1e-4f));
            Assert.That(Vector3.Transform(Vector3.UnitX, quarter).Y, Is.EqualTo(wing).Within(1e-4f));
        }

        [Test]
        public void FlipBeginsAndEndsAtHomeAndNeverTurnsBack()
        {
            var home = Quaternion.CreateFromYawPitchRoll(1f, 0.5f, -2f);
            var flip = new Flip(ShipInput.None, home, LeastSteering);
            Assert.That(Apart(flip.At(0f), home), Is.LessThan(1e-3f));
            Assert.That(Apart(flip.At(1f), home), Is.LessThan(1e-3f));
            Assert.That(Apart(flip.At(2f), home), Is.LessThan(1e-3f));
            Assert.That(Apart(flip.At(0.5f), home), Is.EqualTo(MathF.PI).Within(1e-3f));
            var turned = 0f;
            for (var step = 1; step <= 100; step++)
                turned += Apart(flip.At(step / 100f), flip.At((step - 1) / 100f));
            Assert.That(turned, Is.EqualTo(2f * MathF.PI).Within(0.02f));
        }

        [Test]
        public void FlipTakesTheRollOfItsChoiceBackOnTheWay([Values(-1f, 1f)] float side, [Values(0.4f, 3f)] float rolled)
        {
            var before = Quaternion.CreateFromYawPitchRoll(1f, 0.5f, 0f);
            var now = before * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -side * rolled);
            var flip = new Flip(new ShipInput(new Vector3(side, 0f, 0f)), now, LeastSteering, -side * rolled);
            Assert.That(Apart(flip.Home, before), Is.LessThan(1e-3f));
            Assert.That(Apart(flip.At(0f), now), Is.LessThan(1e-3f), "It must not jump.");
            Assert.That(Apart(flip.At(1f), before), Is.LessThan(1e-3f));
            var turned = 0f;
            for (var step = 1; step <= 100; step++)
                turned += Apart(flip.At(step / 100f), flip.At((step - 1) / 100f));
            Assert.That(turned, Is.EqualTo(2f * MathF.PI - rolled).Within(0.02f), "The roll is a part of the turn.");
        }

        /// <summary>In radians.</summary>
        private static float Apart(Quaternion one, Quaternion other)
        {
            var turn = one * Quaternion.Conjugate(other);
            return 2f * MathF.Atan2(new Vector3(turn.X, turn.Y, turn.Z).Length(), MathF.Abs(turn.W));
        }
    }
}
