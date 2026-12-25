using System.Linq;
using System.Net;
using System.Net.Sockets;
using Afterburn.Net;
using Afterburn.Rules;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterburn.Client
{
    /// <summary>
    /// Hosting or joining a match without leaving the flight: a small label at the bottom left, and a panel with
    /// buttons above it. It has its own copies of the controls it needs, because it changes nothing in the game.
    /// </summary>
    public sealed class MultiplayerPanel : MonoBehaviour
    {
        /// <summary>The last address the player joined, on this PC.</summary>
        public const string AddressKey = "Afterburn.HostAddress";

        private const int LongestAddress = 15;

        private Multiplayer multiplayer;
        private PlayerControls controls;
        private GameTuningData tuning;
        private SettingsPanel settingsPanel;
        private string arena;
        private InputAction toggle;
        private InputAction first;
        private InputAction second;
        private InputAction confirm;
        private InputAction escape;
        private InputAction click;
        private InputAction pointer;
        private Keyboard typing;

        // Of a phone or a tablet, while the player types the address. Null otherwise.
        private TouchScreenKeyboard phoneKeyboard;
        private bool mouseSteered;
        private string address;
        private string ownAddress;
        private GameMode mode = GameMode.Duel;
        private MultiplayerLayout layout;

        // Everything the layout was made for.
        private (Vector2 screen, float textHeight, bool open, SessionState state, bool host, SessionEnd? problem,
            string address, (string ownAddress, bool hidesLabel, string mode) rest) laidOut;

        public bool IsOpen { get; private set; }

        /// <summary>Whether the player took the menu off the screen, and this label with it. The keys still work.</summary>
        public bool HidesLabel { private get; set; }

        /// <param name="newArena">The scene of this flight, to host a match in.</param>
        /// <param name="newTuning">The values of the game, for a match on this PC.</param>
        /// <param name="newSettingsPanel">Never open together with this one. Null for a player who has none.</param>
        public void Begin(
            InputActionAsset controlsAsset, PlayerControls newControls, Multiplayer newMultiplayer, string newArena,
            GameTuningData newTuning, SettingsPanel newSettingsPanel)
        {
            settingsPanel = newSettingsPanel;
            (controls, multiplayer, arena, tuning) = (newControls, newMultiplayer, newArena, newTuning);
            toggle = Copy("ToggleMultiplayer");
            first = Copy("MultiplayerFirst");
            second = Copy("MultiplayerSecond");
            confirm = Copy("MultiplayerConfirm");
            escape = Copy("ReleaseMouse");
            click = Copy("CaptureMouse");
            pointer = Copy("Pointer");
            address = PlayerPrefs.GetString(AddressKey, "");
            ownAddress = LocalAddress.Find();

            InputAction Copy(string name)
            {
                var action = controlsAsset.FindAction(name, throwIfNotFound: true).Clone();
                action.Enable();
                return action;
            }
        }

        /// <summary>Call once per frame, before anything else uses the mouse.</summary>
        /// <returns>Whether the mouse did something here, so that nothing else may use it.</returns>
        public bool Read()
        {
            if (IsOpen && settingsPanel != null && settingsPanel.IsOpen)
            {
                // The settings have just opened, and need the mouse now.
                Close();
                controls.MouseCaptured = false;
            }
            if (phoneKeyboard != null)
                return ReadPhoneKeyboard();
            if (toggle.WasPressedThisFrame())
                Toggle();
            var shown = LayoutFor(new Vector2(Screen.width, Screen.height));
            var clicked = click.WasPressedThisFrame() && !controls.MouseCaptured;
            var position = pointer.ReadValue<Vector2>();
            position.y = Screen.height - position.y;
            if (clicked && shown.ShowsLabel && shown.Label.Contains(position))
            {
                Toggle();
                return true;
            }
            if (!IsOpen)
                return false;
            if (escape.WasPressedThisFrame())
            {
                Close();
                // The mouse steers again if it did before, and this press must not free it.
                return true;
            }

            // Before a session there are two main buttons and the one for the mode; Enter still joins.
            var off = multiplayer.Session.State == SessionState.Off;
            var main = off ? 1 : shown.Buttons.Count - 2;
            var pressed = first.WasPressedThisFrame() ? 0
                : second.WasPressedThisFrame() && main > 0 ? 1
                : confirm.WasPressedThisFrame() ? main
                : off && typing != null && typing.mKey.wasPressedThisFrame ? MultiplayerLayout.ModeIndex
                : clicked ? shown.Buttons.ToList().FindIndex(button => button.Contains(position)) : -1;
            if (clicked && UsesPhoneKeyboard && shown.AddressField.Contains(position))
                OpenPhoneKeyboard();
            else if (pressed == shown.Buttons.Count - 1)
                Close();
            else if (pressed >= 0)
                Press(pressed);
            return clicked && shown.Panel.Contains(position);
        }

        /// <summary>Frees the mouse to open, and afterwards gives it back to the flight if it had it.</summary>
        public void Toggle()
        {
            // It gives the mouse back first.
            if (!IsOpen && settingsPanel != null)
                settingsPanel.Close();
            IsOpen = !IsOpen;
            if (IsOpen)
            {
                // The PC may have changed its network since the arena opened.
                ownAddress = LocalAddress.Find();
                mouseSteered = controls.MouseCaptured;
                controls.MouseCaptured = false;
                typing = Keyboard.current;
                if (typing != null)
                    typing.onTextInput += Type;
                return;
            }
            controls.MouseCaptured = mouseSteered;
            StopTyping();
        }

        public void Close()
        {
            if (IsOpen)
                Toggle();
        }

        /// <summary>What to show now. The last layout stays until something changes.</summary>
        public MultiplayerLayout LayoutFor(Vector2 screen)
        {
            var session = multiplayer.Session;
            var wanted = (screen, tuning.Display.ControlsTextHeight, IsOpen, session.State, session.IsHost,
                multiplayer.Problem, address, (ownAddress, HidesLabel, mode.Name));
            if (layout == null || !wanted.Equals(laidOut))
            {
                laidOut = wanted;
                layout = new MultiplayerLayout(
                    screen, tuning.Display, IsOpen, session.State, session.IsHost, multiplayer.Problem, address,
                    ownAddress, HidesLabel, mode, UsesPhoneKeyboard);
            }
            return layout;
        }

        /// <summary>Whether another PC can have this address. Unity's transport takes no names.</summary>
        public static bool IsAddress(string text) =>
            text.Split('.').Length == 4 && IPAddress.TryParse(text, out var parsed)
            && parsed.AddressFamily == AddressFamily.InterNetwork;

        /// <summary>What the player has typed after one more character.</summary>
        public static string Typed(string address, char character)
        {
            if (character == '\b')
                return address.Length == 0 ? address : address.Substring(0, address.Length - 1);
            // The key next to 0 on the keypad gives a comma in some languages.
            var wanted = character == ',' ? '.' : character;
            return address.Length < LongestAddress && (wanted == '.' || wanted >= '0' && wanted <= '9')
                ? address + wanted : address;
        }

        /// <summary>The address in what a phone's keyboard gives, which can hold spaces and other characters.</summary>
        public static string AddressIn(string text) => (text ?? "").Aggregate("", Typed);

        private void Type(char character)
        {
            if (multiplayer.Session.State == SessionState.Off)
                address = Typed(address, character);
        }

        private void Press(int button)
        {
            if (multiplayer.Session.State != SessionState.Off)
            {
                Close();
                multiplayer.Leave();
            }
            else if (button == MultiplayerLayout.ModeIndex)
                mode = GameMode.Next(mode);
            else if (button == 0)
            {
                Close();
                multiplayer.Host(arena, tuning, mode);
            }
            else if (UsesPhoneKeyboard && !IsAddress(address))
                OpenPhoneKeyboard();
            else
                Join();
        }

        private static bool UsesPhoneKeyboard => Application.isMobilePlatform && TouchScreenKeyboard.isSupported;

        /// <summary>
        /// The keyboard for web addresses, because Android takes only one point in the ones for numbers.
        /// </summary>
        private void OpenPhoneKeyboard() =>
            phoneKeyboard = TouchScreenKeyboard.Open(address, TouchScreenKeyboardType.URL, false);

        private void Join()
        {
            if (!IsAddress(address))
                return;
            PlayerPrefs.SetString(AddressKey, address);
            PlayerPrefs.Save();
            Close();
            multiplayer.Join(address, tuning.Network);
        }

        /// <summary>Joins once the player confirms the address. Nothing else uses the fingers until then.</summary>
        private bool ReadPhoneKeyboard()
        {
            var status = phoneKeyboard.status;
            if (status != TouchScreenKeyboard.Status.Canceled)
                address = AddressIn(phoneKeyboard.text);
            if (status == TouchScreenKeyboard.Status.Visible)
                return true;
            phoneKeyboard = null;
            if (status == TouchScreenKeyboard.Status.Done)
                Join();
            return true;
        }

        private void StopTyping()
        {
            if (typing != null)
                typing.onTextInput -= Type;
            typing = null;
        }

        private void OnGUI()
        {
            GUI.depth = ScreenDrawing.Depth;
            if (Event.current.type == EventType.Repaint)
                LayoutFor(new Vector2(Screen.width, Screen.height)).Drawing.Draw();
        }

        private void OnDestroy()
        {
            StopTyping();
            foreach (var action in new[] { toggle, first, second, confirm, escape, click, pointer })
                action?.Dispose();
        }
    }
}
