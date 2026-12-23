using System.Numerics;
using NUnit.Framework;

namespace Afterburn.Rules.Tests
{
    public sealed class ShipInputTests
    {
        [Test]
        public void DiagonalMoveIsNotStrongerThanAStraightOne()
        {
            Assert.That(new ShipInput(Vector3.One).Move.Length(), Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void PartialMoveIsKept()
        {
            Assert.That(new ShipInput(new Vector3(0f, 0.25f, 0f)).Move.Y, Is.EqualTo(0.25f));
        }

        [Test]
        public void TurnIsLimited()
        {
            var input = new ShipInput(Vector3.Zero, 5f, -5f);
            Assert.That(input.Yaw, Is.EqualTo(1f));
            Assert.That(input.Pitch, Is.EqualTo(-1f));
        }

        [Test]
        public void InvalidNumbersBecomeNoInput()
        {
            var input = new ShipInput(new Vector3(float.NaN, float.PositiveInfinity, 0f), float.NaN, float.NegativeInfinity);
            Assert.That(input, Is.EqualTo(ShipInput.None));
        }

        [Test]
        public void RepeatingAnInputKeepsTheSteeringButNotThePress()
        {
            var pressed = new ShipInput(Vector3.UnitX, 0.5f, -0.5f, toggleEngines: true, dash: true);
            Assert.That(pressed.WithoutPresses(), Is.EqualTo(new ShipInput(Vector3.UnitX, 0.5f, -0.5f)));
            Assert.That(pressed.WithoutPresses(), Is.Not.EqualTo(pressed));
        }
    }
}
