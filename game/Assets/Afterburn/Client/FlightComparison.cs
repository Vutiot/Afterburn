using System;
using System.Collections.Generic;
using System.Linq;
using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>
    /// What Al needs to compare flight models: a tab for each of them and a button for the speed limit, the
    /// speed, how the active model flies, and the list of its controls. It only draws. PlayerControls finds
    /// the clicks, because Unity's own buttons do not work with the Input System.
    /// </summary>
    public sealed class FlightComparison : MonoBehaviour
    {
        private FlightModel? model;
        private bool speedLimitOn;
        private float speed;
        private float highestSpeed;
        private float controlsSecondsLeft;
        private bool keepsControls;
        private DisplayTuning display;
        private float speedLimit;
        private bool mouseCaptured;
        private FlightComparisonLayout layout;

        // Everything the layout was made for, besides the screen. An eighth value would leave garbage every time.
        private (float textHeight, float controlsTextHeight, FlightModel model, bool speedLimitOn, float speedLimit,
            bool showsControls, bool mouseCaptured) laidOut;

        /// <summary>
        /// One for each of FlightModels.Offered, in pixels from the bottom left of the screen, like the mouse.
        /// </summary>
        public IReadOnlyList<Rect> ModelTabs =>
            Layout?.ModelTabs.Select(FromBottom).ToArray() ?? Array.Empty<Rect>();

        /// <summary>In pixels from the bottom left of the screen, like the mouse.</summary>
        public Rect SpeedLimitButton => Layout == null ? default : FromBottom(Layout.SpeedLimitButton);

        /// <summary>For as long as another panel needs the place of the list of controls.</summary>
        public bool HidesControls { get; set; }

        public bool ShowsControls => !HidesControls && (keepsControls || controlsSecondsLeft > 0f);

        /// <summary>Since the last switch of the flight model or the speed limit.</summary>
        public float HighestSpeed => highestSpeed;

        private FlightComparisonLayout Layout => LayoutFor(new Vector2(Screen.width, Screen.height));

        /// <summary>
        /// What to show now. Null before the first tick. A new layout is a lot of garbage, so the last one stays
        /// until something changes.
        /// </summary>
        public FlightComparisonLayout LayoutFor(Vector2 screen)
        {
            if (model == null || display == null)
                return null;
            var wanted = (display.TextHeight, display.ControlsTextHeight, model.Value, speedLimitOn, speedLimit,
                ShowsControls, mouseCaptured);
            if (layout == null || layout.Screen != screen || !wanted.Equals(laidOut))
            {
                laidOut = wanted;
                layout = new FlightComparisonLayout(
                    screen, display, model.Value, speedLimitOn, speedLimit, ShowsControls, mouseCaptured);
            }
            layout.ShowSpeed(speed, highestSpeed);
            return layout;
        }

        /// <summary>Call after every tick.</summary>
        public void Record(FlightModel newModel, bool newSpeedLimitOn, float newSpeed, DisplayTuning tuning)
        {
            var switched = newModel != model || newSpeedLimitOn != speedLimitOn;
            if (newModel != model)
            {
                controlsSecondsLeft = tuning.ControlsSeconds;
                keepsControls = false;
            }
            highestSpeed = switched ? newSpeed : Mathf.Max(highestSpeed, newSpeed);
            model = newModel;
            speedLimitOn = newSpeedLimitOn;
            speed = newSpeed;
        }

        /// <summary>
        /// Hides the list of controls, or shows it until the next call or the next switch of the flight model.
        /// </summary>
        public void ToggleControls()
        {
            keepsControls = !ShowsControls;
            controlsSecondsLeft = 0f;
        }

        /// <summary>Call once per frame.</summary>
        /// <param name="newMouseCaptured">Whether the mouse steers now, so it cannot click.</param>
        public void Show(GameTuningData tuning, float seconds, bool newMouseCaptured = false)
        {
            display = tuning.Display;
            mouseCaptured = newMouseCaptured;
            speedLimit = tuning.SpeedLimit;
            controlsSecondsLeft = Mathf.Max(0f, controlsSecondsLeft - seconds);
        }

        public static string DescribeSpeedLimit(bool on, float limit) =>
            limit > 0f ? $"Plafond {limit:0} m/s : {(on ? "ON" : "OFF")}" : "Plafond : aucun";

        public static string DescribeSpeed(float speed, float highest) =>
            $"Vitesse {speed:0} m/s     Max {highest:0} m/s";

        private void OnGUI()
        {
            GUI.depth = ScreenDrawing.Depth;
            if (Event.current.type == EventType.Repaint)
                Layout?.Drawing.Draw();
        }

        private static Rect FromBottom(Rect place) =>
            new Rect(place.x, Screen.height - place.yMax, place.width, place.height);
    }
}
