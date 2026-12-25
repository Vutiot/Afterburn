using System.Collections.Generic;
using System.Linq;
using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>The buttons on a touch screen, one for each thing a keyboard or a controller can press.</summary>
    public enum TouchButton
    {
        Dash,
        Flip,
        ForceField,
        Grapple,
        DropCargo,
        Engines,
        Up,
        Down,
        Menu,
    }

    /// <summary>
    /// Where the touch controls are. Places are in pixels from the top left of the screen, like the rest of
    /// the drawing. The left side of the screen steers like the left stick, and the free part of the right
    /// side turns the Ship, like the mouse.
    /// </summary>
    public sealed class TouchLayout
    {
        public static readonly TouchButton[] Buttons =
        {
            TouchButton.Dash, TouchButton.Flip, TouchButton.ForceField, TouchButton.Grapple,
            TouchButton.DropCargo, TouchButton.Engines, TouchButton.Up, TouchButton.Down, TouchButton.Menu,
        };

        public readonly Vector2 Screen;

        /// <summary>The size of the main buttons, and the unit of everything else.</summary>
        public readonly float Unit;

        /// <summary>How far a finger goes from where it began for a full push of the stick.</summary>
        public float StickRadius => Unit * 1.4f;

        /// <summary>The buttons that do something now. The others are neither drawn nor touched.</summary>
        public IReadOnlyList<TouchButton> Offered { get; }

        /// <param name="model">Only the Rocket can flip.</param>
        /// <param name="inMatch">The powers need opponents, and only a match has the Cargo.</param>
        public TouchLayout(Vector2 screen, FlightModel model = FlightModel.Rocket, bool inMatch = true)
        {
            Offered = Buttons.Where(button => button switch
            {
                TouchButton.Flip => model == FlightModel.Rocket,
                TouchButton.ForceField or TouchButton.Grapple or TouchButton.DropCargo => inMatch,
                _ => true,
            }).ToArray();
            Screen = screen;
            Unit = Mathf.Round(Mathf.Min(screen.x, screen.y) * 0.16f);
        }

        /// <summary>A finger that begins here steers.</summary>
        public Rect StickZone => new Rect(0f, 0f, Mathf.Round(Screen.x * 0.4f), Screen.y);

        /// <summary>A finger that begins here, and not on a button, turns the Ship.</summary>
        public Rect LookZone => new Rect(Mathf.Round(Screen.x * 0.4f), 0f, Screen.x - Mathf.Round(Screen.x * 0.4f), Screen.y);

        public Rect PlaceOf(TouchButton button)
        {
            var (u, edge) = (Unit, Mathf.Round(Unit * 0.25f));
            var (right, bottom) = (Screen.x - edge, Screen.y - edge);
            var small = Mathf.Round(u * 0.7f);
            switch (button)
            {
                // Under the right thumb, which also turns the Ship: the main buttons are in a corner.
                case TouchButton.Dash:
                    return new Rect(right - u, bottom - u, u, u);
                case TouchButton.Flip:
                    return new Rect(right - 2f * u - edge, bottom - u, u, u);
                case TouchButton.ForceField:
                    return new Rect(right - u, bottom - 2f * u - edge, u, u);
                case TouchButton.Grapple:
                    return new Rect(right - 2f * u - edge, bottom - 2f * u - edge, u, u);
                case TouchButton.DropCargo:
                    return new Rect(right - small, bottom - 3f * u - small - 2f * edge, small, small);
                case TouchButton.Engines:
                    return new Rect(right - 2f * small - edge, edge, small, small);
                case TouchButton.Menu:
                    return new Rect(right - small, edge, small, small);
                case TouchButton.Up:
                    return new Rect(edge, Mathf.Round(Screen.y * 0.5f) - small - edge / 2f, small, small);
                default:
                    return new Rect(edge, Mathf.Round(Screen.y * 0.5f) + edge / 2f, small, small);
            }
        }

        /// <summary>The button at this place, or null.</summary>
        public TouchButton? ButtonAt(Vector2 position)
        {
            foreach (var button in Offered)
            {
                if (PlaceOf(button).Contains(position))
                    return button;
            }
            return null;
        }

        public static string Label(TouchButton button)
        {
            switch (button)
            {
                case TouchButton.Dash: return "DASH";
                case TouchButton.Flip: return "FLIP";
                case TouchButton.ForceField: return "FIELD";
                case TouchButton.Grapple: return "HOOK";
                case TouchButton.DropCargo: return "DROP";
                case TouchButton.Engines: return "ENG";
                case TouchButton.Up: return "UP";
                case TouchButton.Down: return "DN";
                default: return "MENU";
            }
        }
    }
}
