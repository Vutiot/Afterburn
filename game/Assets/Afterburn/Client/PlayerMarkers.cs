using System.Collections.Generic;
using System.Linq;
using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>
    /// How far away something is and in which direction, through walls: the Cargo and the place to deliver it, a
    /// Carrier in the colour of their team, or in a free flight every other player.
    /// </summary>
    public sealed class PlayerMarkers : MonoBehaviour
    {
        private static readonly Color[] TeamColors = { new Color(1f, 0.55f, 0.1f), new Color(0.3f, 0.65f, 1f) };

        private readonly List<(Vector2 place, string words, Color color)> markers =
            new List<(Vector2, string, Color)>();
        private float textHeight;

        // Where the markers may be, as shares of the screen from the top left: below the flight models, above the row
        // of arenas, and next to what RoundDisplay writes at the left.
        private const float Highest = 0.24f;
        private const float Lowest = 0.79f;
        private const float ColumnTop = 0.5f;
        private const float ColumnWidth = 0.38f;

        /// <summary>Call once per frame after the camera has moved, and then Add or AddShip for each marker.</summary>
        public void Begin(DisplayTuning tuning)
        {
            markers.Clear();
            textHeight = tuning.TextHeight;
        }

        /// <param name="name">Comes before the distance.</param>
        public void Add(Camera view, Vector3 own, Vector3 place, string name, Color color)
        {
            var where = TravelMarker.PlaceOf(view, place);
            var words = $"{name}{Vector3.Distance(own, place):0} m";
            markers.Add((where, IsInPicture(view, place) ? words : Towards(where, words), color));
        }

        /// <summary>Whether the camera looks at it, with or without a wall in between.</summary>
        public static bool IsInPicture(Camera view, Vector3 place)
        {
            var seen = view.WorldToViewportPoint(place);
            return seen.z > 0f && seen.x > 0f && seen.x < 1f && seen.y > 0f && seen.y < 1f;
        }

        /// <summary>With an arrow to where the player has to turn.</summary>
        /// <param name="where">At the edge of the screen, from (0, 0) at the bottom left to (1, 1).</param>
        public static string Towards(Vector2 where, string words)
        {
            var side = where - new Vector2(0.5f, 0.5f);
            if (Mathf.Abs(side.x) >= Mathf.Abs(side.y))
                return side.x < 0f ? $"← {words}" : $"{words} →";
            return side.y < 0f ? $"↓ {words}" : $"↑ {words}";
        }

        public void AddShip(Camera view, Vector3 own, Vector3 ship, string name, int team) =>
            Add(view, own, ship, name, TeamColors[team % TeamColors.Length]);

        private void OnGUI()
        {
            GUI.depth = ScreenDrawing.Depth + 1;
            if (Event.current.type != EventType.Repaint || markers.Count == 0)
                return;
            Draw(new Vector2(Screen.width, Screen.height), markers, textHeight).Draw();
        }

        /// <param name="markers">Each place is from (0, 0) at the bottom left to (1, 1) at the top right.</param>
        public static ScreenDrawing Draw(
            Vector2 screen, IReadOnlyList<(Vector2 place, string words, Color color)> markers, float textHeight)
        {
            var drawing = new ScreenDrawing();
            foreach (var (place, words, color) in markers)
            {
                // As wide for every number, so that it does not tremble.
                var widest = new string(words.Select(letter => char.IsDigit(letter) ? '8' : letter).ToArray());
                // In a narrow window it has to fit next to the column.
                var fontSize = ScreenDrawing.LargestFontSize(textHeight * screen.y,
                    size => ScreenDrawing.WidthOf(widest, size) + size <= (1f - ColumnWidth) * screen.x);
                var size = new Vector2(
                    ScreenDrawing.WidthOf(widest, fontSize) + fontSize, ScreenDrawing.HeightOfRow(fontSize));
                // Above it, so that it stays visible itself.
                var middle = new Vector2(place.x * screen.x, (1f - place.y) * screen.y - 1.5f * size.y);
                var box = new Rect(middle - size / 2f, size);
                box.y = Mathf.Clamp(box.y, Highest * screen.y, Lowest * screen.y - size.y);
                var left = box.yMax > ColumnTop * screen.y ? ColumnWidth * screen.x : 0f;
                box.x = Mathf.Clamp(box.x, left, screen.x - size.x);
                // The Cargo is often in the same direction as the place to deliver it.
                box.y = FindRoom(box, drawing, Highest * screen.y);
                drawing.AddLabel(box, words, fontSize, color, ScreenDrawing.OnAccent);
            }
            return drawing;
        }

        /// <summary>Directly above what is there already, or below it when that would be too high.</summary>
        private static float FindRoom(Rect box, ScreenDrawing drawing, float highest)
        {
            var wanted = box.y;
            while (FindOverlap() is Rect above)
                box.y = above.yMin - box.height - 1f;
            if (box.y >= highest)
                return box.y;
            box.y = wanted;
            while (FindOverlap() is Rect below)
                box.y = below.yMax + 1f;
            return box.y;

            Rect? FindOverlap()
            {
                foreach (var other in drawing.Boxes)
                {
                    if (other.place.Overlaps(box))
                        return other.place;
                }
                return null;
            }
        }
    }
}
