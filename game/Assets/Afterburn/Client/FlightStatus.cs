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

        public static string Describe(bool enginesOn) => enginesOn ? "Engines ON" : "Engines OFF";

        /// <summary>Call once per frame.</summary>
        public void Show(bool enginesOn, DisplayTuning tuning)
        {
            text = Describe(enginesOn);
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
