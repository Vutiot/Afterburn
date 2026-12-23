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
        private readonly InputAction vertical;
        private readonly InputAction turn;
        private readonly InputAction mouseTurn;
        private readonly InputAction captureMouse;
        private readonly InputAction releaseMouse;

        // Mouse movement waits here until a tick uses it, so none is lost between ticks.
        private Vector2 pendingMousePixels;

        public PlayerControls(InputActionAsset source)
        {
            // A copy, so that several players or tests never share enabled state.
            actions = UnityEngine.Object.Instantiate(source);
            var map = actions.FindActionMap("Flight", throwIfNotFound: true);
            move = map.FindAction("Move", throwIfNotFound: true);
            vertical = map.FindAction("Vertical", throwIfNotFound: true);
            turn = map.FindAction("Turn", throwIfNotFound: true);
            mouseTurn = map.FindAction("MouseTurn", throwIfNotFound: true);
            captureMouse = map.FindAction("CaptureMouse", throwIfNotFound: true);
            releaseMouse = map.FindAction("ReleaseMouse", throwIfNotFound: true);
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

        /// <summary>Reads the input for the coming ticks, which together last <paramref name="seconds"/>.</summary>
        public ShipInput Read(GameTuningData tuning, float seconds)
        {
            var stickMove = move.ReadValue<Vector2>();
            var wantedTurn = turn.ReadValue<Vector2>();

            var mouseDegreesPerSecond = pendingMousePixels * (tuning.Controls.MouseDegreesPerPixel / seconds);
            pendingMousePixels = Vector2.zero;
            wantedTurn.x += mouseDegreesPerSecond.x / tuning.Flight.YawSpeed;
            wantedTurn.y += mouseDegreesPerSecond.y / tuning.Flight.PitchSpeed;

            return new ShipInput(
                new System.Numerics.Vector3(stickMove.x, vertical.ReadValue<float>(), stickMove.y),
                wantedTurn.x,
                tuning.Controls.InvertPitch ? -wantedTurn.y : wantedTurn.y);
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
    }
}
