using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>A line of text about the Ship, until the game has a real display.</summary>
    public sealed class FlightStatus : MonoBehaviour
    {
        private string text = "";
        private float textHeight;
        private GUIStyle style;

        public static string Describe(bool enginesOn, float dashSecondsLeft)
        {
            // Rounded up, so it never shows 0 seconds before the Dash is ready.
            var tenths = Mathf.CeilToInt(dashSecondsLeft * 10f);
            var dash = tenths > 0 ? $"in {tenths / 10}.{tenths % 10} s" : "READY";
            return $"Engines {(enginesOn ? "ON" : "OFF")}     Dash {dash}";
        }

        /// <summary>Call once per frame.</summary>
        public void Show(bool enginesOn, float dashSecondsLeft, DisplayTuning tuning)
        {
            text = Describe(enginesOn, dashSecondsLeft);
            textHeight = tuning.TextHeight;
        }

        private void OnGUI()
        {
            style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, fontStyle = FontStyle.Bold };
            var pixels = Mathf.RoundToInt(textHeight * Screen.height);
            style.fontSize = pixels;
            GUI.Label(new Rect(0f, 0f, Screen.width, Screen.height - pixels), text, style);
        }
    }
}
