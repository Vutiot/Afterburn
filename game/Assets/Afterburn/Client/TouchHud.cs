using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>Draws the touch stick and buttons over the flight.</summary>
    public sealed class TouchHud : MonoBehaviour
    {
        private static readonly Color Pressed = new Color(0.4f, 1f, 0.7f, 0.55f);
        private static readonly Color Idle = new Color(1f, 1f, 1f, 0.16f);

        private TouchControls controls;

        public void Show(TouchControls shown) => controls = shown;

        private void OnGUI()
        {
            if (controls == null || Event.current.type != EventType.Repaint)
                return;
            GUI.depth = ScreenDrawing.Depth + 1;
            var tracker = controls.Tracker;
            var layout = controls.Layout;
            var drawing = new ScreenDrawing();
            foreach (var button in TouchLayout.Buttons)
            {
                var place = layout.PlaceOf(button);
                drawing.AddLabel(
                    place, TouchLayout.Label(button), Mathf.RoundToInt(layout.Unit * 0.22f),
                    tracker.IsHeld(button) ? Pressed : Idle, Color.white);
            }
            if (tracker.StickBegan is Vector2 began)
            {
                var half = layout.Unit * 0.5f;
                drawing.AddBox(new Rect(began.x - half, began.y - half, half * 2f, half * 2f), Idle);
                var at = tracker.StickAt;
                drawing.AddBox(new Rect(at.x - half / 2f, at.y - half / 2f, half, half), Pressed);
            }
            drawing.Draw();
        }
    }
}
