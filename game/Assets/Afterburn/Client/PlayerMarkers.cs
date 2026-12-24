using System.Collections.Generic;
using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>
    /// How far away the other players are and in which direction, through walls, in the colour of their team.
    /// Provisional: once the Cargo is in the game, only its Carrier is visible like this.
    /// </summary>
    public sealed class PlayerMarkers : MonoBehaviour
    {
        private static readonly Color[] TeamColors = { new Color(1f, 0.55f, 0.1f), new Color(0.3f, 0.65f, 1f) };

        private readonly List<(Vector2 place, string words, Color color)> markers =
            new List<(Vector2, string, Color)>();
        private float textHeight;

        /// <summary>Call once per frame after the camera has moved, and then Add for every other player.</summary>
        public void Begin(DisplayTuning tuning)
        {
            markers.Clear();
            textHeight = tuning.ControlsTextHeight;
        }

        public void Add(Camera view, Vector3 own, Vector3 other, int team) => markers.Add(
            (TravelMarker.PlaceOf(view, other), $"{Vector3.Distance(own, other):0} m", TeamColors[team % TeamColors.Length]));

        private void OnGUI()
        {
            GUI.depth = ScreenDrawing.Depth + 1;
            if (Event.current.type != EventType.Repaint || markers.Count == 0)
                return;
            var drawing = new ScreenDrawing();
            var fontSize = Mathf.Max(1, Mathf.RoundToInt(textHeight * Screen.height));
            var size = new Vector2(ScreenDrawing.WidthOf("8888 m", fontSize) + fontSize, ScreenDrawing.HeightOfRow(fontSize));
            foreach (var (place, words, color) in markers)
            {
                // Above the Ship, which stays visible.
                var middle = new Vector2(place.x * Screen.width, (1f - place.y) * Screen.height - 1.5f * size.y);
                var box = new Rect(middle - size / 2f, size);
                box.x = Mathf.Clamp(box.x, 0f, Screen.width - size.x);
                box.y = Mathf.Clamp(box.y, 0f, Screen.height - size.y);
                drawing.AddLabel(box, words, fontSize, color, ScreenDrawing.OnAccent);
            }
            drawing.Draw();
        }
    }
}
