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

        /// <summary>Otherwise a finger that does not press quite to the end slowly loses the speed of a Dash.</summary>
        [TestCase(1f, 1f)]
        [TestCase(0.93f, 1f)]
        [TestCase(0.4625f, 0.5f)]
        [TestCase(0f, 0f)]
        public void RightTriggerIsFullALittleBeforeItsEnd(float pull, float expected)
        {
            Set(InputSystem.AddDevice<Gamepad>().rightTrigger, pull);
            var input = Read();
            Assert.That(input.RightTrigger, Is.EqualTo(expected).Within(0.001f));
            Assert.That(input.Move.Y, Is.EqualTo(expected).Within(0.001f), "It climbs in Actuel.");
        }

        /// <summary>The drift and the brake must begin where Al knows them, so nothing beyond a rest is changed.</summary>
        [TestCase(0.09f, 0f)]
        [TestCase(0.2f, 0.2f)]
        [TestCase(0.5f, 0.5f)]
        [TestCase(1f, 1f)]
        public void FingerThatRestsOnTheLeftTriggerDoesNotBrake(float pull, float expected)
        {
            Set(InputSystem.AddDevice<Gamepad>().leftTrigger, pull);
            Assert.That(Read().LeftTrigger, Is.EqualTo(expected).Within(0.001f));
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

        [Test]
        public void SouthButtonAndFFlip()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            foreach (var button in new[] { gamepad.buttonSouth, keyboard.fKey })
            {
                Assert.That(ReadWhilePressing(button), Is.EqualTo(new ShipInput(default, flip: true)), button.name);
                Assert.That(Read(), Is.EqualTo(ShipInput.None));
            }
        }

        [Test]
        public void EastButtonAndRDropTheCargo()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            foreach (var button in new[] { gamepad.buttonEast, keyboard.rKey })
            {
                Assert.That(ReadWhilePressing(button), Is.EqualTo(new ShipInput(default, dropCargo: true)), button.name);
                Assert.That(Read(), Is.EqualTo(ShipInput.None));
            }
        }

        [Test]
        public void EveryPowerHasItsButtons()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            foreach (var button in new[] { gamepad.buttonWest, mouse.rightButton, keyboard.gKey })
                Assert.That(ReadWhilePressing(button), Is.EqualTo(new ShipInput(default, forceField: true)), button.name);
            foreach (var button in new[] { gamepad.buttonNorth, mouse.middleButton, keyboard.vKey })
                Assert.That(ReadWhilePressing(button), Is.EqualTo(new ShipInput(default, grapple: true)), button.name);
        }

        [Test]
        public void RawControlsReachTheInputSeparately()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            Set(gamepad.leftStick, new Vector2(1f, 0f));
            Set(gamepad.rightTrigger, 0.8f);
            Set(gamepad.leftTrigger, 0.3f);
            var input = Read();
            Assert.That(input.Stick.X, Is.EqualTo(1f).Within(0.01f));
            Assert.That(input.RightTrigger, Is.EqualTo(0.8f / 0.925f).Within(0.01f));
            Assert.That(input.LeftTrigger, Is.EqualTo(0.3f).Within(0.01f));
            Assert.That(input.Keys, Is.EqualTo(System.Numerics.Vector3.Zero));
        }

        [Test]
        public void StickAndArrowsHoldATurn()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Set(gamepad.rightStick, new Vector2(1f, 0f));
            Assert.That(Read().HeldTurn.X, Is.EqualTo(1f).Within(0.01f));
            Set(gamepad.rightStick, Vector2.zero);
            Assert.That(ReadWhilePressing(keyboard.upArrowKey).HeldTurn, Is.EqualTo(System.Numerics.Vector2.UnitY));
        }

        [Test]
        public void MovementKeysKeepFullStrengthTogether()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Press(keyboard.wKey);
            Press(keyboard.dKey);
            Press(keyboard.spaceKey);
            Assert.That(Read().Keys, Is.EqualTo(System.Numerics.Vector3.One));
            Release(keyboard.spaceKey);
            Press(keyboard.leftShiftKey);
            var input = Read();
            Assert.That(input.Keys, Is.EqualTo(new System.Numerics.Vector3(1f, -1f, 1f)));
            Assert.That(input.Stick, Is.EqualTo(System.Numerics.Vector2.Zero));
            Assert.That(input.LeftTrigger, Is.EqualTo(0f));
        }

        [Test]
        public void TabAndTheDirectionalPadAskForAnotherFlightModel()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            foreach (var button in new[] { gamepad.dpad.right, keyboard.tabKey })
            {
                Assert.That(ReadWhilePressing(button).NextModel, Is.True, button.name);
                Assert.That(Read(), Is.EqualTo(ShipInput.None));
            }
            Assert.That(ReadWhilePressing(gamepad.dpad.left).PreviousModel, Is.True);
            Assert.That(Read(), Is.EqualTo(ShipInput.None));
        }

        [Test]
        public void AltTabLeavesTheFlightModelAlone([Values] bool rightAlt)
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var alt = rightAlt ? keyboard.rightAltKey : keyboard.leftAltKey;
            Press(alt);
            PressAndRelease(keyboard.tabKey);
            PressAndRelease(keyboard.tabKey);
            Release(alt);
            Assert.That(Read(), Is.EqualTo(ShipInput.None));
            Assert.That(ReadWhilePressing(keyboard.tabKey).NextModel, Is.True);
        }

        [Test]
        public void PAndTheDirectionalPadSwitchTheSpeedLimit()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            foreach (var button in new[] { gamepad.dpad.up, keyboard.pKey })
            {
                Assert.That(ReadWhilePressing(button).ToggleSpeedLimit, Is.True, button.name);
                Assert.That(Read(), Is.EqualTo(ShipInput.None));
            }
        }

        [Test]
        public void HAndTheDirectionalPadShowOrHideTheControlsWithoutTouchingTheGame()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            foreach (var button in new[] { gamepad.dpad.down, keyboard.hKey })
            {
                Assert.That(controls.TakeControlsListToggle(), Is.False);
                Assert.That(ReadWhilePressing(button), Is.EqualTo(ShipInput.None), button.name);
                Assert.That(controls.TakeControlsListToggle(), Is.True, button.name);
                Assert.That(controls.TakeControlsListToggle(), Is.False, button.name);
            }
        }

        [Test]
        public void ClickOnATabOrAButtonActsOnceAndNeverCapturesTheMouse()
        {
            var tabs = new[] { new Rect(100f, 900f, 100f, 50f), new Rect(210f, 900f, 100f, 50f) };
            var speedLimit = new Rect(320f, 900f, 200f, 50f);
            var mouse = InputSystem.AddDevice<Mouse>();

            foreach (var model in new[] { FlightModel.Hover, FlightModel.Rocket })
            {
                Assert.That(Click(mouse, tabs[FlightModels.PlaceOf(model)].center, tabs, speedLimit), Is.False);
                Assert.That(Read(), Is.EqualTo(new ShipInput(default, chosenModel: model)));
                Assert.That(Read(), Is.EqualTo(ShipInput.None));
            }

            Assert.That(Click(mouse, speedLimit.center, tabs, speedLimit), Is.False);
            Assert.That(Read(), Is.EqualTo(new ShipInput(default, toggleSpeedLimit: true)));
            Assert.That(Read(), Is.EqualTo(ShipInput.None));

            Assert.That(Click(mouse, tabs[0].min - Vector2.one, tabs, speedLimit), Is.True);
            Assert.That(Read(), Is.EqualTo(ShipInput.None));
        }

        [Test]
        public void ClickBesideThemLeavesTheMouseFreeWhileAPanelNeedsIt()
        {
            var tab = new Rect(100f, 900f, 100f, 50f);
            var mouse = InputSystem.AddDevice<Mouse>();
            foreach (var position in new[] { Vector2.one, tab.center })
            {
                Move(mouse.position, position);
                Press(mouse.leftButton);
                Assert.That(controls.UpdateMouse(new[] { tab }, default, mayCapture: false), Is.False);
                Release(mouse.leftButton);
                Assert.That(Read().ChosenModel, Is.EqualTo(position == Vector2.one ? (FlightModel?)null : FlightModel.Hover));
            }
        }

        [Test]
        public void SettingsReachTheInputOnceAndTheLastOnesWin()
        {
            var (one, other) = (
                FlightSettings.None.With(FlightModel.Hover, FlightSetting.Gravity, 20f),
                FlightSettings.None.With(FlightModel.Hover, FlightSetting.Gravity, 30f));
            controls.AskFor(one);
            controls.AskFor(other);
            Assert.That(Read(), Is.EqualTo(new ShipInput(default, settings: other)));
            Assert.That(Read(), Is.EqualTo(ShipInput.None));
        }

        [Test]
        public void ClickOnATabDropsThePressesThatWaitWithIt()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var tab = new Rect(100f, 900f, 100f, 50f);

            PressAndRelease(keyboard.tabKey);
            PressAndRelease(keyboard.tabKey);
            PressAndRelease(gamepad.dpad.left);
            Click(mouse, tab.center, new[] { tab }, default);
            PressAndRelease(keyboard.tabKey);
            Assert.That(Read(), Is.EqualTo(new ShipInput(default, chosenModel: FlightModel.Hover)));
            Assert.That(Read(), Is.EqualTo(ShipInput.None));
            Assert.That(ReadWhilePressing(keyboard.tabKey).NextModel, Is.True);
        }

        /// <summary>
        /// Whether it asked to capture the mouse. Unity without a window never does it, so a test cannot see more.
        /// </summary>
        private bool Click(Mouse mouse, Vector2 position, Rect[] tabs, Rect speedLimit)
        {
            Move(mouse.position, position);
            Press(mouse.leftButton);
            var captures = controls.UpdateMouse(tabs, speedLimit);
            Release(mouse.leftButton);
            Assert.That(controls.UpdateMouse(tabs, speedLimit), Is.False);
            return captures;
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
