using System.Linq;
using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>
    /// What Al needs to compare flight models: a button for the model and one for the speed limit, the
    /// speed, and for a few seconds the controls. It only draws. PlayerControls finds the clicks, because
    /// Unity's own buttons do not work with the Input System.
    /// </summary>
    public sealed class FlightComparison : MonoBehaviour
    {
        // In heights of a line of text.
        private const float ButtonHeight = 1.6f;
        private const float ModelButtonWidth = 9f;
        private const float SpeedLimitButtonWidth = 12f;
        private const float Gap = 0.5f;
        private const float LineSpacing = 1.35f;

        private static readonly Color Background = new Color(0f, 0f, 0f, 0.6f);
        private static readonly Color ButtonColor = new Color(0.1f, 0.35f, 0.6f, 0.9f);
        private static readonly Color SwitchedOffColor = new Color(0.3f, 0.3f, 0.3f, 0.9f);

        // Widths of the columns: action, gamepad, keyboard.
        private static readonly float[] Columns = { 13f, 10.5f, 10f };

        private FlightModel? model;
        private bool speedLimitOn;
        private float speed;
        private float highestSpeed;
        private float controlsSecondsLeft;
        private DisplayTuning display;
        private float speedLimit;
        private GUIStyle style;

        /// <summary>In pixels from the bottom left of the screen, like the mouse.</summary>
        public Rect ModelButton => display == null ? default : Buttons(ScreenSize, display).model;

        /// <summary>In pixels from the bottom left of the screen, like the mouse.</summary>
        public Rect SpeedLimitButton => display == null ? default : Buttons(ScreenSize, display).speedLimit;

        public bool ShowsControls => controlsSecondsLeft > 0f;

        /// <summary>Since the last switch of the flight model or the speed limit.</summary>
        public float HighestSpeed => highestSpeed;

        private static Vector2 ScreenSize => new Vector2(Screen.width, Screen.height);

        /// <summary>Call after every tick.</summary>
        public void Record(FlightModel newModel, bool newSpeedLimitOn, float newSpeed, DisplayTuning tuning)
        {
            var switched = newModel != model || newSpeedLimitOn != speedLimitOn;
            if (newModel != model)
                controlsSecondsLeft = tuning.ControlsSeconds;
            highestSpeed = switched ? newSpeed : Mathf.Max(highestSpeed, newSpeed);
            model = newModel;
            speedLimitOn = newSpeedLimitOn;
            speed = newSpeed;
        }

        /// <summary>Call once per frame.</summary>
        public void Show(GameTuningData tuning, float seconds)
        {
            display = tuning.Display;
            speedLimit = tuning.SpeedLimit;
            controlsSecondsLeft = Mathf.Max(0f, controlsSecondsLeft - seconds);
        }

        public static string DescribeSpeedLimit(bool on, float limit) =>
            limit > 0f ? $"Plafond {limit:0} m/s : {(on ? "ON" : "OFF")}" : "Plafond : aucun";

        public static string DescribeSpeed(float speed, float highest) =>
            $"Vitesse {speed:0} m/s     Max {highest:0} m/s";

        /// <summary>Side by side at the top, in the middle. Measured from the bottom left.</summary>
        public static (Rect model, Rect speedLimit) Buttons(Vector2 screen, DisplayTuning tuning)
        {
            var unit = tuning.TextHeight * screen.y;
            var left = (screen.x - (ModelButtonWidth + Gap + SpeedLimitButtonWidth) * unit) / 2f;
            var bottom = screen.y - (Gap + ButtonHeight) * unit;
            return (
                new Rect(left, bottom, ModelButtonWidth * unit, ButtonHeight * unit),
                new Rect(left + (ModelButtonWidth + Gap) * unit, bottom, SpeedLimitButtonWidth * unit, ButtonHeight * unit));
        }

        private void OnGUI()
        {
            if (model == null || display == null || Event.current.type != EventType.Repaint)
                return;
            style ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = false };
            style.normal.textColor = Color.white;

            var unit = display.TextHeight * Screen.height;
            DrawButton(ModelButton, $"Vol : {FlightModelLook.Name(model.Value)}", ButtonColor);
            DrawButton(SpeedLimitButton, DescribeSpeedLimit(speedLimitOn, speedLimit),
                speedLimitOn ? ButtonColor : SwitchedOffColor);

            var below = (2f * Gap + ButtonHeight) * unit;
            DrawText(new Rect(0f, below, Screen.width, unit * LineSpacing),
                DescribeSpeed(speed, highestSpeed), display.ControlsTextHeight, TextAnchor.UpperCenter);
            if (ShowsControls)
                DrawControls(new Vector2(Gap * unit, below + unit * LineSpacing));
        }

        /// <summary>At the top left, away from the Ship in the middle.</summary>
        private void DrawControls(Vector2 corner)
        {
            var controls = FlightModelLook.Controls(model.Value).ToArray();
            var unit = display.ControlsTextHeight * Screen.height;
            var line = unit * LineSpacing;
            var margin = unit * Gap;
            Fill(new Rect(corner.x, corner.y, Columns.Sum() * unit + 2f * margin, (controls.Length + 2) * line + 2f * margin),
                Background);

            corner += new Vector2(margin, margin);
            DrawText(new Rect(corner.x, corner.y, Columns.Sum() * unit, line),
                FlightModelLook.Hint(model.Value), display.ControlsTextHeight, TextAnchor.UpperLeft);
            DrawLine(1, new FlightModelLook.Control("", "MANETTE", "CLAVIER"));
            for (var i = 0; i < controls.Length; i++)
                DrawLine(i + 2, controls[i]);

            void DrawLine(int row, FlightModelLook.Control control)
            {
                var place = new Rect(corner.x, corner.y + row * line, 0f, line);
                var texts = new[] { control.Action, control.Gamepad, control.Keyboard };
                for (var column = 0; column < texts.Length; column++)
                {
                    place.width = Columns[column] * unit;
                    DrawText(place, texts[column], display.ControlsTextHeight, TextAnchor.UpperLeft);
                    place.x += place.width;
                }
            }
        }

        private void DrawButton(Rect fromBottom, string text, Color color)
        {
            var place = new Rect(fromBottom.x, Screen.height - fromBottom.yMax, fromBottom.width, fromBottom.height);
            Fill(place, color);
            DrawText(place, text, display.TextHeight, TextAnchor.MiddleCenter);
        }

        private void DrawText(Rect place, string text, float height, TextAnchor anchor)
        {
            style.alignment = anchor;
            style.fontSize = Mathf.RoundToInt(height * Screen.height);
            style.Draw(place, text, false, false, false, false);
        }

        private static void Fill(Rect place, Color color) =>
            GUI.DrawTexture(place, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);
    }
}
