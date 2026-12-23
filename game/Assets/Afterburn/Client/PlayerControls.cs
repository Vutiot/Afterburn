using System;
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
        private readonly PressCounter toggleEngines;
        private readonly PressCounter dash;

        // Mouse movement waits here until the Ship can turn that far. Only a flick beyond
        // MouseCarrySeconds of full turning is cut, so the Ship never keeps turning for long.
        private Vector2 pendingMousePixels;

        public PlayerControls(InputActionAsset source)
        {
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
            toggleEngines = new PressCounter(map.FindAction("ToggleEngines", throwIfNotFound: true));
            dash = new PressCounter(map.FindAction("Dash", throwIfNotFound: true));
            map.Enable();
        }

        /// <summary>Call once per frame. The mouse steers only after a click in the game, until Escape.</summary>
        public void UpdateMouse()
        {
            if (captureMouse.WasPressedThisFrame())
                Cursor.lockState = CursorLockMode.Locked;
            else if (releaseMouse.WasPressedThisFrame())
                Cursor.lockState = CursorLockMode.None;
            else if (Cursor.lockState == CursorLockMode.Locked)
                pendingMousePixels += mouseTurn.ReadValue<Vector2>();
        }

        /// <summary>
        /// Reads the input for the coming ticks, which together last <paramref name="seconds"/>.
        /// It hands out each press once, so only the first of these ticks may use it.
        /// </summary>
        public ShipInput Read(GameTuningData tuning, float seconds)
        {
            var stickMove = move.ReadValue<Vector2>();
            var wantedTurn = turn.ReadValue<Vector2>();

            wantedTurn.x += TakeMouseTurn(ref pendingMousePixels.x, tuning.Flight.YawSpeed, tuning.Controls, seconds);
            wantedTurn.y += TakeMouseTurn(ref pendingMousePixels.y, tuning.Flight.PitchSpeed, tuning.Controls, seconds);

            return new ShipInput(
                new System.Numerics.Vector3(stickMove.x, climb.ReadValue<float>() - descend.ReadValue<float>(), stickMove.y),
                wantedTurn.x,
                tuning.Controls.InvertPitch ? -wantedTurn.y : wantedTurn.y,
                toggleEngines.Take(),
                dash.Take());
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
            Cursor.lockState = CursorLockMode.None;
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

            public PressCounter(InputAction button) => button.performed += _ => waiting++;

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
