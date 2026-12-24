using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>A small ring on the screen where the Ship is going, which is not always where its nose points.</summary>
    public sealed class TravelMarker : MonoBehaviour
    {
        private const int TextureSize = 64;

        // How far from the middle to the edge of the screen the marker may go, from 0 to 1.
        private const float Edge = 0.94f;

        private Texture2D ring;
        private Vector2? position;
        private float size;

        /// <summary>Call once per frame, after the camera has moved.</summary>
        public void Show(Camera view, Vector3 ship, Vector3 velocity, DisplayTuning tuning)
        {
            position = Place(view, ship, velocity, tuning);
            size = tuning.MarkerHeight;
        }

        /// <summary>
        /// From (0, 0) at the bottom left to (1, 1) at the top right. It stays at the edge for a direction
        /// outside the picture, and there is none for a Ship that hardly moves.
        /// </summary>
        public static Vector2? Place(Camera view, Vector3 ship, Vector3 velocity, DisplayTuning tuning)
        {
            if (velocity.magnitude < tuning.MarkerLeastSpeed)
                return null;
            return PlaceOf(view, ship + velocity.normalized * tuning.MarkerDistance);
        }

        /// <summary>The same for a point in the world. It stays at the edge for one outside the picture.</summary>
        public static Vector2 PlaceOf(Camera view, Vector3 point)
        {
            var ahead = view.transform.InverseTransformPoint(point);
            // Next to or behind the camera, only the side it is on counts, and the edge below holds it.
            var depth = Mathf.Max(ahead.z, 0.01f);
            var halfHeight = Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
            var offset = new Vector2(ahead.x / view.aspect, ahead.y) / (halfHeight * depth);
            var furthest = Mathf.Max(Mathf.Abs(offset.x), Mathf.Abs(offset.y));
            if (furthest > Edge)
                offset *= Edge / furthest;
            return (offset + Vector2.one) / 2f;
        }

        private void OnGUI()
        {
            // Behind the list of controls, which has to stay readable. Unity reads this after every event, so it
            // is set for all of them.
            GUI.depth = ScreenDrawing.Depth + 1;
            if (position == null || Event.current.type != EventType.Repaint)
                return;
            if (ring == null)
                ring = CreateRing();
            var pixels = size * Screen.height;
            GUI.DrawTexture(new Rect(
                position.Value.x * Screen.width - pixels / 2f,
                (1f - position.Value.y) * Screen.height - pixels / 2f, pixels, pixels), ring);
        }

        /// <summary>A ring with a dot in the middle, with soft edges.</summary>
        private static Texture2D CreateRing()
        {
            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, mipChain: false);
            var middle = (TextureSize - 1) / 2f;
            for (var y = 0; y < TextureSize; y++)
            {
                for (var x = 0; x < TextureSize; x++)
                {
                    var fromMiddle = new Vector2(x - middle, y - middle).magnitude / middle;
                    var onRing = 1f - Mathf.Clamp01((Mathf.Abs(fromMiddle - 0.8f) - 0.08f) * 12f);
                    var onDot = 1f - Mathf.Clamp01((fromMiddle - 0.12f) * 12f);
                    texture.SetPixel(x, y, new Color(0.4f, 1f, 0.9f, Mathf.Max(onRing, onDot)));
                }
            }
            texture.Apply();
            return texture;
        }

        private void OnDestroy() => Destroy(ring);
    }
}
