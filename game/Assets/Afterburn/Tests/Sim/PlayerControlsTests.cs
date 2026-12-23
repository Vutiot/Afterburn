using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterburn.Sim.Tests
{
    public sealed class PlayerControlsTests : InputTestFixture
    {
        private const float FrameSeconds = 1f / 60f;
        private PlayerControls controls;

        public override void Setup()
        {
            base.Setup();
            controls = new PlayerControls(FlightWorld.Load<InputActionAsset>("Client/FlightControls.inputactions"));
        }

        public override void TearDown()
        {
            controls.Dispose();
            base.TearDown();
        }

        [Test]
        public void ControllerSteersEveryAxis()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            Set(gamepad.leftStick, new Vector2(1f, 0f));
            Assert.That(Read().Move.X, Is.EqualTo(1f).Within(0.01f));
            Set(gamepad.leftStick, new Vector2(0f, 1f));
            Assert.That(Read().Move.Z, Is.EqualTo(1f).Within(0.01f));
            Set(gamepad.leftStick, Vector2.zero);
            Set(gamepad.leftTrigger, 1f);
            Assert.That(Read().Move.Y, Is.EqualTo(-1f).Within(0.01f));
            Set(gamepad.rightStick, new Vector2(1f, 0f));
            Assert.That(Read().Yaw, Is.EqualTo(1f).Within(0.01f));
            Set(gamepad.rightStick, new Vector2(0f, 1f));
            Assert.That(Read().Pitch, Is.EqualTo(1f).Within(0.01f));
        }

        [Test]
        public void ALightTouchOnOneTriggerDoesNotCancelTheOther()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            Set(gamepad.rightTrigger, 1f);
            Set(gamepad.leftTrigger, 0.02f);
            Assert.That(Read().Move.Y, Is.EqualTo(0.98f).Within(0.005f));
        }

        [Test]
        public void KeyboardSteersEveryAxis()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Assert.That(ReadWhilePressing(keyboard.wKey).Move.Z, Is.EqualTo(1f));
            Assert.That(ReadWhilePressing(keyboard.sKey).Move.Z, Is.EqualTo(-1f));
            Assert.That(ReadWhilePressing(keyboard.aKey).Move.X, Is.EqualTo(-1f));
            Assert.That(ReadWhilePressing(keyboard.dKey).Move.X, Is.EqualTo(1f));
            Assert.That(ReadWhilePressing(keyboard.spaceKey).Move.Y, Is.EqualTo(1f));
            Assert.That(ReadWhilePressing(keyboard.leftShiftKey).Move.Y, Is.EqualTo(-1f));
            Assert.That(ReadWhilePressing(keyboard.rightArrowKey).Yaw, Is.EqualTo(1f));
            Assert.That(ReadWhilePressing(keyboard.upArrowKey).Pitch, Is.EqualTo(1f));
        }

        [Test]
        public void LeftShoulderAndTheKeyInThePlaceOfQToggleTheEngines()
        {
            // The Input System names keys by their place, so this is the key marked A on an AZERTY keyboard.
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            foreach (var button in new[] { gamepad.leftShoulder, keyboard.qKey })
            {
                Assert.That(Read().ToggleEngines, Is.False);
                Assert.That(ReadWhilePressing(button).ToggleEngines, Is.True, button.name);
                Assert.That(Read().ToggleEngines, Is.False);
            }
        }

        [Test]
        public void RightShoulderAndEDash()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            foreach (var button in new[] { gamepad.rightShoulder, keyboard.eKey })
            {
                Assert.That(Read().Dash, Is.False);
                Assert.That(ReadWhilePressing(button).Dash, Is.True, button.name);
                Assert.That(Read().Dash, Is.False);
            }
        }

        private ShipInput Read() => controls.Read(FlightWorld.Tuning, FrameSeconds);

        private ShipInput ReadWhilePressing(UnityEngine.InputSystem.Controls.ButtonControl key)
        {
            Press(key);
            var input = Read();
            Release(key);
            return input;
        }
    }
}
