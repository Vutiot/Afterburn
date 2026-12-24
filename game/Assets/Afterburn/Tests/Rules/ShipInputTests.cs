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
        public void KeysStayAtFullStrengthOnEveryAxis()
        {
            Assert.That(new ShipInput(new Vector3(1f, -1f, 5f)).Keys, Is.EqualTo(new Vector3(1f, -1f, 1f)));
            var input = new ShipInput(Vector3.UnitZ, keys: Vector3.One);
            Assert.That(input.Move, Is.EqualTo(Vector3.UnitZ));
            Assert.That(input.Keys, Is.EqualTo(Vector3.One));
        }

        [Test]
        public void TurnIsHeldUnlessTheMouseAsksForIt()
        {
            Assert.That(new ShipInput(default, 0.5f, -3f).HeldTurn, Is.EqualTo(new Vector2(0.5f, -1f)));
            var mouse = new ShipInput(default, 0.5f, 1f, heldTurn: new Vector2(0f, 2f));
            Assert.That(mouse.Yaw, Is.EqualTo(0.5f));
            Assert.That(mouse.HeldTurn, Is.EqualTo(Vector2.UnitY));
        }

        [Test]
        public void SticksAndTriggersAreLimitedAndInvalidNumbersBecomeNoInput()
        {
            var tooFar = new ShipInput(default, stick: new Vector2(-3f, 7f), rightTrigger: 2f, leftTrigger: -1f);
            Assert.That(tooFar.Stick, Is.EqualTo(new Vector2(-1f, 1f)));
            Assert.That(tooFar.RightTrigger, Is.EqualTo(1f));
            Assert.That(tooFar.LeftTrigger, Is.EqualTo(0f));

            var invalid = new ShipInput(
                default, keys: new Vector3(float.NaN, float.PositiveInfinity, 0f),
                stick: new Vector2(float.NaN, float.NegativeInfinity),
                rightTrigger: float.NaN, leftTrigger: float.PositiveInfinity,
                heldTurn: new Vector2(float.NaN, float.PositiveInfinity));
            Assert.That(invalid, Is.EqualTo(ShipInput.None));
        }

        [TestCase((FlightModel)(-1))]
        [TestCase((FlightModel)4)]
        public void UnknownFlightModelIsNoRequest(FlightModel unknown) =>
            Assert.That(new ShipInput(default, chosenModel: unknown), Is.EqualTo(ShipInput.None));

        [Test]
        public void ChoosingTheFirstFlightModelIsARequest() =>
            Assert.That(new ShipInput(default, chosenModel: FlightModel.Hover), Is.Not.EqualTo(ShipInput.None));

        [Test]
        public void RepeatingAnInputKeepsTheRawControlsButNoRequest()
        {
            var pressed = new ShipInput(
                default, 0f, 0f, nextModel: true, previousModel: true, toggleSpeedLimit: true,
                keys: Vector3.One, stick: new Vector2(0.1f, 0.2f), rightTrigger: 0.3f, leftTrigger: 0.4f,
                heldTurn: new Vector2(0.5f, 0.6f), chosenModel: FlightModel.Rocket, flip: true, dropCargo: true, forceField: true,
                grapple: true);
            Assert.That(pressed.WithoutPresses(), Is.EqualTo(new ShipInput(
                default, keys: Vector3.One, stick: new Vector2(0.1f, 0.2f), rightTrigger: 0.3f, leftTrigger: 0.4f,
                heldTurn: new Vector2(0.5f, 0.6f))));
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
