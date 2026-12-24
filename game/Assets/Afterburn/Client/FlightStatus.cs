using System.Collections.Generic;
using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>What the Ship can do now, at the bottom of the screen, until the game has a real display.</summary>
    public sealed class FlightStatus : MonoBehaviour
    {
        private bool enginesOn;
        private float dashSecondsLeft;
        private bool? drifting;
        private DisplayTuning display;

        public static string DescribeEngines(bool on) => $"Moteurs {(on ? "ON" : "OFF")}";

        public static string DescribeDash(float secondsLeft)
        {
            // Rounded up, so it never shows 0 seconds before the Dash is ready.
            var tenths = Mathf.CeilToInt(secondsLeft * 10f);
            return tenths > 0 ? $"Dash dans {tenths / 10},{tenths % 10} s" : "Dash prêt";
        }

        public static string DescribeDrift(bool on) => $"Drift {(on ? "ON" : "OFF")}";

        /// <summary>Call once per frame.</summary>
        /// <param name="newDrifting">Null for a flight model that has no drift.</param>
        public void Show(bool newEnginesOn, float newDashSecondsLeft, bool? newDrifting, DisplayTuning tuning)
        {
            enginesOn = newEnginesOn;
            dashSecondsLeft = newDashSecondsLeft;
            drifting = newDrifting;
            display = tuning;
        }

        /// <summary>Cut Engines and a drift stand out, because the Ship then flies in another way.</summary>
        public static ScreenDrawing Draw(
            Vector2 screen, bool enginesOn, float dashSecondsLeft, bool? drifting, DisplayTuning tuning)
        {
            var longest = new List<string> { DescribeEngines(false), DescribeDash(8.8f) };
            if (drifting != null)
                longest.Add(DescribeDrift(false));
            var unit = tuning.TextHeight * screen.y;
            var (places, fontSize) = ScreenDrawing.Row(
                screen.x, unit / 2f, screen.y - unit / 2f - ScreenDrawing.HeightOfRow(Mathf.RoundToInt(unit)), unit,
                longest.ToArray());

            var drawing = new ScreenDrawing();
            drawing.AddLabel(places[0], DescribeEngines(enginesOn), fontSize, !enginesOn, ScreenDrawing.Background);
            drawing.AddLabel(places[1], DescribeDash(dashSecondsLeft), fontSize, false, ScreenDrawing.Background);
            if (drifting is bool drifts)
                drawing.AddLabel(places[2], DescribeDrift(drifts), fontSize, drifts, ScreenDrawing.Background);
            return drawing;
        }

        private void OnGUI()
        {
            if (display != null && Event.current.type == EventType.Repaint)
                Draw(new Vector2(Screen.width, Screen.height), enginesOn, dashSecondsLeft, drifting, display).Draw();
        }
    }
}
