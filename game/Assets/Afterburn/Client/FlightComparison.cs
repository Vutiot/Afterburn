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
        private FlightComparisonLayout layout;

        /// <summary>In the order of FlightModel, in pixels from the bottom left of the screen, like the mouse.</summary>
        public IReadOnlyList<Rect> ModelTabs =>
            Layout?.ModelTabs.Select(FromBottom).ToArray() ?? Array.Empty<Rect>();

        /// <summary>In pixels from the bottom left of the screen, like the mouse.</summary>
        public Rect SpeedLimitButton => Layout == null ? default : FromBottom(Layout.SpeedLimitButton);

        public bool ShowsControls => keepsControls || controlsSecondsLeft > 0f;

        /// <summary>Since the last switch of the flight model or the speed limit.</summary>
        public float HighestSpeed => highestSpeed;

        /// <summary>
        /// Null before the first tick. Between two calls of Show it stays the same, so a click finds what was
        /// last drawn.
        /// </summary>
        private FlightComparisonLayout Layout
        {
            get
            {
                if (model == null || display == null)
                    return null;
                var screen = new Vector2(Screen.width, Screen.height);
                if (layout == null || layout.Screen != screen)
                    layout = new FlightComparisonLayout(
                        screen, display, model.Value, speedLimitOn, speedLimit, speed, highestSpeed, ShowsControls);
                return layout;
            }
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
        public void Show(GameTuningData tuning, float seconds)
        {
            display = tuning.Display;
            speedLimit = tuning.SpeedLimit;
            controlsSecondsLeft = Mathf.Max(0f, controlsSecondsLeft - seconds);
            layout = null;
        }

        public static string DescribeSpeedLimit(bool on, float limit) =>
            limit > 0f ? $"Plafond {limit:0} m/s : {(on ? "ON" : "OFF")}" : "Plafond : aucun";

        public static string DescribeSpeed(float speed, float highest) =>
            $"Vitesse {speed:0} m/s     Max {highest:0} m/s";

        private void OnGUI()
        {
            if (Event.current.type == EventType.Repaint)
                Layout?.Drawing.Draw();
        }

        private static Rect FromBottom(Rect place) =>
            new Rect(place.x, Screen.height - place.yMax, place.width, place.height);
    }
}
