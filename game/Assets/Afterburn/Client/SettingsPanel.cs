using System;
using Afterburn.Rules;
using Afterburn.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterburn.Client
{
    /// <summary>
    /// Sliders to change how the active flight model feels while flying it. It has its own copies of the few
    /// controls it needs. It changes nothing in the game: it asks for settings through the player's input, and the
    /// game applies them in a tick. It also keeps them for the next session.
    /// </summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        private InputAction toggle;
        private InputAction click;
        private InputAction pointer;
        private PlayerControls controls;
        private MatchSimulation simulation;
        private FlightComparison comparison;

        // What the player asked for. The game follows with its next tick. With two players, the last one to ask
        // would also decide what the other one had adjusted.
        private FlightSettings settings;
        private (FlightModel model, FlightSetting setting)? dragged;
        private bool mouseSteered;
        private bool copied;
        private SettingsPanelLayout layout;

        // Everything the layout was made for.
        private (FlightComparisonLayout above, bool open, FlightModel model, FlightSettings settings, int originals,
            FlightSettings leftOut, bool copied) laidOut;

        public bool IsOpen { get; private set; }

        /// <summary>Where the text with all the settings goes.</summary>
        public Action<string> Clipboard { get; set; } = text => GUIUtility.systemCopyBuffer = text;

        /// <summary>Asks the game at once for what was saved in the last session.</summary>
        /// <param name="newComparison">What is on the screen already, to stay away from.</param>
        public void Begin(
            InputActionAsset controlsAsset, PlayerControls newControls, MatchSimulation newSimulation,
            FlightComparison newComparison)
        {
            (controls, simulation, comparison) = (newControls, newSimulation, newComparison);
            toggle = Copy("ToggleSettings");
            click = Copy("CaptureMouse");
            pointer = Copy("Pointer");
            var saved = SavedSettings.Load();
            settings = saved.WithoutOriginals(simulation.Originals);
            // Or it would come back as a change when the originals change once more.
            if (!settings.Equals(saved))
                SavedSettings.Save(settings);
            controls.AskFor(settings);

            InputAction Copy(string name)
            {
                var action = controlsAsset.FindAction(name, throwIfNotFound: true).Clone();
                action.Enable();
                return action;
            }
        }

        /// <summary>Call once per frame, before anything else uses the mouse.</summary>
        /// <returns>Whether the mouse does something here now, so that nothing else may use it.</returns>
        public bool Read()
        {
            if (toggle.WasPressedThisFrame())
                Toggle();
            if (dragged != null)
            {
                Drag();
                return true;
            }
            var shown = LayoutFor(new Vector2(Screen.width, Screen.height));
            // A captured mouse has no pointer, so it cannot be on anything.
            if (shown == null || controls.MouseCaptured || !click.WasPressedThisFrame())
                return false;
            return Click(shown, Pointer);
        }

        /// <summary>Frees the mouse to open, and afterwards gives it back to the flight if it had it.</summary>
        public void Toggle()
        {
            if (IsOpen)
            {
                EndDrag();
                controls.MouseCaptured = mouseSteered;
            }
            else
            {
                mouseSteered = controls.MouseCaptured;
                controls.MouseCaptured = false;
            }
            IsOpen = !IsOpen;
            comparison.HidesControls = IsOpen;
            copied = false;
        }

        public void Close()
        {
            if (IsOpen)
                Toggle();
        }

        /// <summary>What to show now. Null before the first tick. The last layout stays until something changes.</summary>
        public SettingsPanelLayout LayoutFor(Vector2 screen)
        {
            var above = comparison.LayoutFor(screen);
            if (above == null)
                return null;
            var wanted = (above, IsOpen, simulation.Model, settings, simulation.Originals.Changes, simulation.LeftOut, copied);
            if (layout == null || !wanted.Equals(laidOut))
            {
                laidOut = wanted;
                layout = new SettingsPanelLayout(
                    above, simulation.Originals.Display, IsOpen, simulation.Model, settings, simulation.Originals,
                    simulation.LeftOut, copied);
            }
            return layout;
        }

        /// <summary>From the top left, as everything is drawn.</summary>
        private Vector2 Pointer
        {
            get
            {
                var position = pointer.ReadValue<Vector2>();
                return new Vector2(position.x, Screen.height - position.y);
            }
        }

        private bool Click(SettingsPanelLayout shown, Vector2 position)
        {
            if (shown.Button.Contains(position))
            {
                Toggle();
                return true;
            }
            if (shown.ResetButton.Contains(position))
            {
                Ask(settings.Without(simulation.Model));
                SavedSettings.Save(settings);
            }
            else if (shown.CopyButton.Contains(position))
            {
                Clipboard(SettingsLook.Describe(settings, simulation.Originals));
                copied = true;
            }
            foreach (var (setting, track) in shown.Tracks)
            {
                if (track.Contains(position))
                    dragged = (simulation.Model, setting);
            }
            if (dragged != null)
            {
                // A quick click can be over within this frame.
                FollowMouse();
                Drag();
            }
            return shown.Panel.Contains(position);
        }

        /// <summary>The slider follows the mouse, wherever it goes, until the player lets go or changes the model.</summary>
        private void Drag()
        {
            if (click.IsPressed() && dragged.Value.model == simulation.Model)
                FollowMouse();
            else
                EndDrag();
        }

        private void FollowMouse()
        {
            var (model, setting) = dragged.Value;
            var value = LayoutFor(new Vector2(Screen.width, Screen.height)).ValueAt(setting, Pointer.x);
            // Back at the original, it follows the tuning of the game again.
            Ask(settings.With(model, setting, value).WithoutOriginals(simulation.Originals));
        }

        private void EndDrag()
        {
            if (dragged != null)
                SavedSettings.Save(settings);
            dragged = null;
        }

        private void Ask(FlightSettings wanted)
        {
            if (wanted.Equals(settings))
                return;
            settings = wanted;
            copied = false;
            controls.AskFor(settings);
        }

        private void OnGUI()
        {
            GUI.depth = ScreenDrawing.Depth;
            if (Event.current.type == EventType.Repaint)
                LayoutFor(new Vector2(Screen.width, Screen.height))?.Drawing.Draw();
        }

        private void OnDestroy()
        {
            EndDrag();
            foreach (var action in new[] { toggle, click, pointer })
                action?.Dispose();
        }
    }
}
