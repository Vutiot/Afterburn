using System;
using System.Collections.Generic;
using Afterburn.Rules;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterburn.Client
{
    /// <summary>Turns a controller, or a keyboard and mouse, into ShipInput. Both work at any time.</summary>
    public sealed class PlayerControls : IDisposable
    {
        private readonly InputActionAsset actions;
        private readonly InputAction move;
        private readonly InputAction climb;
        private readonly InputAction descend;
        private readonly InputAction turn;
        private readonly InputAction mouseTurn;
        private readonly InputAction captureMouse;
        private readonly InputAction releaseMouse;
        private readonly InputAction pointer;
        private readonly PressCounter toggleEngines;
        private readonly PressCounter dash;
        private readonly PressCounter flip;
        private readonly PressCounter dropCargo;
        private readonly PressCounter forceField;
        private readonly PressCounter grapple;
        private readonly PressCounter nextModel;
        private readonly PressCounter previousModel;
        private readonly PressCounter toggleSpeedLimit;
        private readonly PressCounter toggleControlsList;
        private readonly PressCounter toggleMenu;

        // The same devices as above, untouched, for flight models that use them in another way.
        private readonly InputAction stick;
        private readonly InputAction rightTrigger;
        private readonly InputAction leftTrigger;
        private readonly InputAction moveKeys;
        private readonly InputAction climbKeys;

        // Mouse movement waits here until the Ship can turn that far. Only a flick beyond
        // MouseCarrySeconds of full turning is cut, so the Ship never keeps turning for long.
        private Vector2 pendingMousePixels;

        // From a click, until it is read.
        private FlightModel? chosenModel;

        // From the settings panel, until it is read.
        private FlightSettings settings;

        private readonly MouseLock mouseLock;

        // Only on a phone or a tablet.
        private readonly TouchControls touch;

        /// <param name="newMouseLock">Only for tests.</param>
        public PlayerControls(InputActionAsset source, MouseLock newMouseLock = null)
        {
            mouseLock = newMouseLock ?? new MouseLock();
            touch = Application.isMobilePlatform ? new TouchControls() : null;
            // A copy, so that several players or tests never share enabled state.
            actions = UnityEngine.Object.Instantiate(source);
            var map = actions.FindActionMap("Flight", throwIfNotFound: true);
            move = map.FindAction("Move", throwIfNotFound: true);
            climb = map.FindAction("Climb", throwIfNotFound: true);
            descend = map.FindAction("Descend", throwIfNotFound: true);
            turn = map.FindAction("Turn", throwIfNotFound: true);
            mouseTurn = map.FindAction("MouseTurn", throwIfNotFound: true);
            captureMouse = map.FindAction("CaptureMouse", throwIfNotFound: true);
            releaseMouse = map.FindAction("ReleaseMouse", throwIfNotFound: true);
            pointer = map.FindAction("Pointer", throwIfNotFound: true);
            toggleEngines = new PressCounter(map.FindAction("ToggleEngines", throwIfNotFound: true));
            dash = new PressCounter(map.FindAction("Dash", throwIfNotFound: true));
            flip = new PressCounter(map.FindAction("Flip", throwIfNotFound: true));
            dropCargo = new PressCounter(map.FindAction("DropCargo", throwIfNotFound: true));
            forceField = new PressCounter(map.FindAction("ForceField", throwIfNotFound: true));
            grapple = new PressCounter(map.FindAction("Grapple", throwIfNotFound: true));
            nextModel = new PressCounter(map.FindAction("NextModel", throwIfNotFound: true));
            previousModel = new PressCounter(map.FindAction("PreviousModel", throwIfNotFound: true));
            toggleSpeedLimit = new PressCounter(map.FindAction("ToggleSpeedLimit", throwIfNotFound: true));
            toggleControlsList = new PressCounter(map.FindAction("ToggleControlsList", throwIfNotFound: true));
            toggleMenu = new PressCounter(map.FindAction("ToggleMenu", throwIfNotFound: true));
            stick = map.FindAction("Stick", throwIfNotFound: true);
            rightTrigger = map.FindAction("RightTrigger", throwIfNotFound: true);
            leftTrigger = map.FindAction("LeftTrigger", throwIfNotFound: true);
            moveKeys = map.FindAction("MoveKeys", throwIfNotFound: true);
            climbKeys = map.FindAction("ClimbKeys", throwIfNotFound: true);
            map.Enable();
        }

        /// <summary>Set it in a match, whose powers have touch buttons of their own.</summary>
        public bool InMatch
        {
            set
            {
                if (touch != null)
                    touch.InMatch = value;
            }
        }

        /// <summary>
        /// Whether the mouse steers. Unity may also free it by itself, for instance in another window.
        /// </summary>
        public bool MouseCaptured
        {
            get => mouseLock.On;
            set => mouseLock.On = value;
        }

        /// <summary>
        /// Call once per frame. The mouse steers only after a click in the game, until Escape. A click on a
        /// tab asks for its flight model instead, and one on the button counts as a press of its key.
        /// </summary>
        /// <param name="modelTabs">
        /// One for each of FlightModels.Offered, in pixels from the bottom left of the screen, like the mouse.
        /// </param>
        /// <param name="speedLimitButton">In the same way.</param>
        /// <param name="mayCapture">Whether a click anywhere else captures the mouse.</param>
        /// <returns>Whether it asked Unity to capture the mouse now.</returns>
        public bool UpdateMouse(IReadOnlyList<Rect> modelTabs, Rect speedLimitButton, bool mayCapture = true)
        {
            if (touch != null)
            {
                // No mouse to hold: a drag turns the Ship, and a tap only clicks.
                pendingMousePixels += touch.Tracker.TakeLook() * TouchControls.LookScale;
                if (captureMouse.WasPressedThisFrame())
                {
                    var position = pointer.ReadValue<Vector2>();
                    var tab = IndexAt(position, modelTabs);
                    if (tab >= 0)
                        chosenModel = FlightModels.Offered[tab];
                    else if (speedLimitButton.Contains(position))
                        toggleSpeedLimit.Add();
                }
                return false;
            }
            if (captureMouse.WasPressedThisFrame())
            {
                // A captured mouse has no pointer, so it cannot be on a tab or a button.
                var free = !MouseCaptured;
                var position = pointer.ReadValue<Vector2>();
                var tab = free ? IndexAt(position, modelTabs) : -1;
                if (tab >= 0)
                    chosenModel = FlightModels.Offered[tab];
                else if (free && speedLimitButton.Contains(position))
                    toggleSpeedLimit.Add();
                else if (mayCapture)
                {
                    MouseCaptured = true;
                    return true;
                }
            }
            else if (releaseMouse.WasPressedThisFrame())
                MouseCaptured = false;
            else if (MouseCaptured)
                pendingMousePixels += mouseTurn.ReadValue<Vector2>();
            return false;
        }

        /// <summary>
        /// True once for each press that shows or hides the list of controls. It is not in the ShipInput,
        /// because it changes nothing in the game.
        /// </summary>
        public bool TakeControlsListToggle() => toggleControlsList.Take();

        /// <summary>The same for the menu around the flight.</summary>
        public bool TakeMenuToggle() => toggleMenu.Take() | (touch != null && touch.Tracker.TakePress(TouchButton.Menu));

        /// <summary>The next Read hands these to the game, once.</summary>
        public void AskFor(FlightSettings wanted) => settings = wanted;

        /// <summary>
        /// Reads the input for the coming ticks, which together last <paramref name="seconds"/>.
        /// It hands out each press once, so only the first of these ticks may use it.
        /// </summary>
        /// <param name="speed">Of the Ship: some flight models turn less at some speeds.</param>
        public ShipInput Read(
            GameTuningData tuning, float seconds, FlightModel model = FlightModel.Hover, float speed = 0f)
        {
            if (touch != null)
                touch.Model = model;
            var turnSpeed = FlightModels.Of(model).TurnSpeed(speed, tuning);
            var touchStick = touch != null ? touch.Tracker.Stick : Vector2.zero;
            var stickMove = Vector2.ClampMagnitude(move.ReadValue<Vector2>() + touchStick, 1f);
            var heldTurn = turn.ReadValue<Vector2>();
            var wantedTurn = heldTurn;
            var pitchSide = tuning.Controls.InvertPitch ? -1f : 1f;
            var keys = moveKeys.ReadValue<Vector2>();
            var leftStick = Vector2.ClampMagnitude(stick.ReadValue<Vector2>() + touchStick, 1f);
            var (chosen, wantedSettings) = (chosenModel, settings);
            (chosenModel, settings) = (null, null);
            var climbing = FullPull(climb.ReadValue<float>(), tuning.Controls)
                + (touch != null && touch.Tracker.IsHeld(TouchButton.Up) ? 1f : 0f);
            var sinking = descend.ReadValue<float>() + (touch != null && touch.Tracker.IsHeld(TouchButton.Down) ? 1f : 0f);
            var leftPull = leftTrigger.ReadValue<float>();
            if (chosen != null)
            {
                // Otherwise a press from just before the click would leave the clicked flight model again.
                nextModel.Clear();
                previousModel.Clear();
            }

            wantedTurn.x += TakeMouseTurn(ref pendingMousePixels.x, turnSpeed.X, tuning.Controls, seconds);
            wantedTurn.y += TakeMouseTurn(ref pendingMousePixels.y, turnSpeed.Y, tuning.Controls, seconds);

            return new ShipInput(
                new System.Numerics.Vector3(stickMove.x, climbing - sinking, stickMove.y),
                wantedTurn.x,
                wantedTurn.y * pitchSide,
                toggleEngines.Take() | Touched(TouchButton.Engines),
                dash.Take() | Touched(TouchButton.Dash),
                nextModel.Take(),
                previousModel.Take(),
                toggleSpeedLimit.Take(),
                new System.Numerics.Vector3(keys.x, climbKeys.ReadValue<float>(), keys.y),
                new System.Numerics.Vector2(leftStick.x, leftStick.y),
                FullPull(rightTrigger.ReadValue<float>(), tuning.Controls),
                leftPull < tuning.Controls.LeftTriggerFrom ? 0f : leftPull,
                new System.Numerics.Vector2(heldTurn.x, heldTurn.y * pitchSide),
                chosen,
                wantedSettings,
                flip.Take() | Touched(TouchButton.Flip),
                dropCargo.Take() | Touched(TouchButton.DropCargo),
                forceField.Take() | Touched(TouchButton.ForceField),
                grapple.Take() | Touched(TouchButton.Grapple));
        }

        private bool Touched(TouchButton button) => touch != null && touch.Tracker.TakePress(button);

        /// <summary>Call while a panel is open that uses the same buttons for something else.</summary>
        public void ForgetPowers()
        {
            if (touch != null)
            {
                touch.Tracker.TakePress(TouchButton.ForceField);
                touch.Tracker.TakePress(TouchButton.Grapple);
            }
            forceField.Clear();
            grapple.Clear();
        }

        /// <summary>The right trigger is full a little before its end. A key is always full.</summary>
        private static float FullPull(float pull, ControlsTuning tuning) =>
            Mathf.Min(1f, pull / tuning.RightTriggerFullFrom);

        /// <summary>-1 for none.</summary>
        private static int IndexAt(Vector2 position, IReadOnlyList<Rect> places)
        {
            for (var i = 0; i < places.Count; i++)
            {
                if (places[i].Contains(position))
                    return i;
            }
            return -1;
        }

        /// <summary>Uses what the Ship can turn in the given time, and keeps the rest for later.</summary>
        private static float TakeMouseTurn(ref float pendingPixels, float turnSpeed, ControlsTuning tuning, float seconds)
        {
            var pixelsPerSecond = turnSpeed / tuning.MouseDegreesPerPixel;
            var used = Mathf.Clamp(pendingPixels, -pixelsPerSecond * seconds, pixelsPerSecond * seconds);
            var carryLimit = pixelsPerSecond * tuning.MouseCarrySeconds;
            pendingPixels = Mathf.Clamp(pendingPixels - used, -carryLimit, carryLimit);
            return used / (pixelsPerSecond * seconds);
        }

        public void Dispose()
        {
            MouseCaptured = false;
            touch?.Dispose();
            actions.Disable();
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(actions);
            else
                UnityEngine.Object.DestroyImmediate(actions);
        }

        /// <summary>Remembers presses until they are read, because many frames run no tick.</summary>
        private sealed class PressCounter
        {
            private int waiting;

            public PressCounter(InputAction button) => button.performed += press =>
            {
                if (!LeavesTheGame(press.control))
                    Add();
            };

            public void Add() => waiting++;

            public void Clear() => waiting = 0;

            /// <summary>Alt+Tab is for Windows and not for the game.</summary>
            private static bool LeavesTheGame(InputControl pressed) =>
                pressed.device is Keyboard keyboard && pressed == keyboard.tabKey && keyboard.altKey.isPressed;

            /// <summary>One press at a time: a second one in the same frame waits for the next read.</summary>
            public bool Take()
            {
                if (waiting == 0)
                    return false;
                waiting--;
                return true;
            }
        }
    }
}
