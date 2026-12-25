using System.Collections.Generic;
using System.Linq;
using Afterburn.Rules;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterburn.Client
{
    /// <summary>
    /// The arenas as a small row just above the state of the Ship. A key, a button or a click asks for another
    /// one. It has its own copies of the controls it needs, because it changes nothing in the game.
    /// </summary>
    public sealed class ArenaChoice : MonoBehaviour
    {
        /// <summary>Names the key as it is marked on an AZERTY keyboard.</summary>
        public const string Reminder = "C / Select : arène";

        // In heights of a line of text.
        private const float Gap = 0.25f;

        private static readonly Color NotYetColor = new Color(0.65f, 0.65f, 0.65f);

        private static bool sessionHasOpenedOne;

        private InputAction next;
        private InputAction click;
        private InputAction pointer;
        private int current;
        private FlightComparison comparison;
        private DisplayTuning display;
        private ScreenDrawing drawing;
        private Rect[] places;

        // Everything the drawing was made for.
        private (Vector2 screen, float textHeight, float controlsTextHeight) drawn;

        /// <summary>
        /// In the order of ArenaScenes, in pixels from the bottom left of the screen, like the mouse. None while the
        /// menu is hidden.
        /// </summary>
        public IReadOnlyList<Rect> Places
        {
            get
            {
                if (DrawingFor(new Vector2(Screen.width, Screen.height)) == null)
                    return new Rect[0];
                return places.Select(place => new Rect(place.x, Screen.height - place.yMax, place.width, place.height))
                    .ToArray();
            }
        }

        /// <summary>The editor keeps static values from one Play to the next, and each is a new session.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void BeginSession() => sessionHasOpenedOne = false;

        public void Begin(InputActionAsset controls, DisplayTuning tuning, string scene)
        {
            display = tuning;
            current = ArenaScenes.IndexOf(scene);
            comparison = GetComponent<FlightComparison>();
            if (comparison != null && current >= 0)
            {
                // The player may have hidden the menu long ago, so the first one also tells how to bring it back.
                if (sessionHasOpenedOne)
                    comparison.Announce(ArenaScenes.All[current].Name);
                else
                    comparison.Announce(ArenaScenes.All[current].Name, FlightModelLook.MenuHidden);
                sessionHasOpenedOne = true;
            }
            next = Copy("NextArena");
            click = Copy("CaptureMouse");
            pointer = Copy("Pointer");

            InputAction Copy(string name)
            {
                var action = controls.FindAction(name, throwIfNotFound: true).Clone();
                action.Enable();
                return action;
            }
        }

        /// <summary>Call once per frame.</summary>
        /// <param name="mouseCaptured">Whether the mouse steers now, so it cannot click.</param>
        /// <param name="clicked">Whether a click was for this row, so nothing else may use it.</param>
        /// <returns>The scene of the arena to go to, or null to stay.</returns>
        public string Read(bool mouseCaptured, out bool clicked)
        {
            clicked = false;
            var wanted = next.WasPressedThisFrame() ? ArenaScenes.After(current) : current;
            if (click.WasPressedThisFrame() && !mouseCaptured)
            {
                var position = pointer.ReadValue<Vector2>();
                var place = Places.ToList().FindIndex(candidate => candidate.Contains(position));
                clicked = place >= 0;
                if (clicked && ArenaScenes.All[place].Exists)
                    wanted = place;
            }
            return wanted == current ? null : ArenaScenes.All[wanted].Scene;
        }

        /// <summary>What to show now, or null while the menu is hidden. The last drawing stays until something changes.</summary>
        public ScreenDrawing DrawingFor(Vector2 screen)
        {
            if (comparison != null && comparison.HidesMenu)
                return null;
            var wanted = (screen, display.TextHeight, display.ControlsTextHeight);
            if (drawing == null || !wanted.Equals(drawn))
            {
                drawn = wanted;
                (drawing, places) = Draw(screen, current, display);
            }
            return drawing;
        }

        /// <param name="current">The arena of this flight. It stands out.</param>
        /// <returns>With the place of each arena, in pixels from the top left.</returns>
        public static (ScreenDrawing drawing, Rect[] places) Draw(Vector2 screen, int current, DisplayTuning tuning)
        {
            var labels = ArenaScenes.All.Select(arena => arena.Label).ToArray();
            var unit = tuning.TextHeight * screen.y;
            var wanted = tuning.ControlsTextHeight * screen.y;
            // With the line that is only there at supersonic speed, so that this row never moves.
            var status = FlightStatus.Draw(screen, true, 0f, null, true, tuning).Boxes.Min(box => box.place.yMin);
            var top = status - Gap * unit - ScreenDrawing.HeightOfRow(Mathf.RoundToInt(wanted));
            var (row, fontSize) = ScreenDrawing.Row(
                screen.x, unit / 2f, top, wanted, labels.Prepend(Reminder).ToArray());

            var drawing = new ScreenDrawing();
            drawing.AddLabel(row[0], Reminder, fontSize, false, ScreenDrawing.Background);
            for (var i = 0; i < labels.Length; i++)
            {
                if (ArenaScenes.All[i].Exists)
                {
                    drawing.AddLabel(row[i + 1], labels[i], fontSize, i == current, ScreenDrawing.ButtonColor);
                    continue;
                }
                drawing.AddBox(row[i + 1], ScreenDrawing.Background);
                drawing.AddText(row[i + 1], labels[i], fontSize, NotYetColor);
            }
            return (drawing, row.Skip(1).ToArray());
        }

        private void OnGUI()
        {
            GUI.depth = ScreenDrawing.Depth;
            if (Event.current.type == EventType.Repaint)
                DrawingFor(new Vector2(Screen.width, Screen.height))?.Draw();
        }

        private void OnDestroy()
        {
            foreach (var action in new[] { next, click, pointer })
                action?.Dispose();
        }
    }
}
