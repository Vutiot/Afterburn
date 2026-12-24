using System.Collections.Generic;
using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>What the Ship can do now, at the bottom of the screen, until the game has a real display.</summary>
    public sealed class FlightStatus : MonoBehaviour
    {
        public const string Supersonic = "SUPERSONIC";

        private bool enginesOn;
        private float dashSecondsLeft;
        private bool? drifting;
        private bool supersonic;
        private DisplayTuning display;
        private ScreenDrawing drawing;

        // Everything the drawing was made for.
        private (Vector2 screen, float textHeight, bool enginesOn, int dashTenthsLeft, bool? drifting, bool supersonic)
            drawn;

        public static string DescribeEngines(bool on) => $"Moteurs {(on ? "ON" : "OFF")}";

        public static string DescribeDash(float secondsLeft)
        {
            var tenths = Tenths(secondsLeft);
            return tenths > 0 ? $"Dash dans {tenths / 10},{tenths % 10} s" : "Dash prêt";
        }

        public static string DescribeDrift(bool on) => $"Drift {(on ? "ON" : "OFF")}";

        /// <summary>Call once per frame.</summary>
        /// <param name="newDrifting">Null for a flight model that has no drift.</param>
        public void Show(
            bool newEnginesOn, float newDashSecondsLeft, bool? newDrifting, bool newSupersonic, DisplayTuning tuning)
        {
            enginesOn = newEnginesOn;
            dashSecondsLeft = newDashSecondsLeft;
            drifting = newDrifting;
            supersonic = newSupersonic;
            display = tuning;
        }

        /// <summary>What to show now. Null before the first Show. The last drawing stays until something changes.</summary>
        public ScreenDrawing DrawingFor(Vector2 screen)
        {
            if (display == null)
                return null;
            var wanted = (screen, display.TextHeight, enginesOn, Tenths(dashSecondsLeft), drifting, supersonic);
            if (drawing == null || !wanted.Equals(drawn))
            {
                drawn = wanted;
                drawing = Draw(screen, enginesOn, dashSecondsLeft, drifting, supersonic, display);
            }
            return drawing;
        }

        /// <summary>
        /// Cut Engines and a drift stand out, because the Ship then flies in another way. A supersonic Ship has
        /// a line of its own above, so that nothing moves when it comes and goes.
        /// </summary>
        public static ScreenDrawing Draw(
            Vector2 screen, bool enginesOn, float dashSecondsLeft, bool? drifting, bool supersonic, DisplayTuning tuning)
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
            if (supersonic)
            {
                var (above, size) = ScreenDrawing.Row(
                    screen.x, unit / 2f, places[0].y - Mathf.Round(unit / 2f) - places[0].height, fontSize, Supersonic);
                drawing.AddLabel(above[0], Supersonic, size, ScreenDrawing.Supersonic, ScreenDrawing.OnAccent);
            }
            return drawing;
        }

        /// <summary>Rounded up, so it never shows 0 seconds before the Dash is ready.</summary>
        private static int Tenths(float seconds) => Mathf.CeilToInt(seconds * 10f);

        private void OnGUI()
        {
            GUI.depth = ScreenDrawing.Depth;
            if (Event.current.type == EventType.Repaint)
                DrawingFor(new Vector2(Screen.width, Screen.height))?.Draw();
        }
    }
}
