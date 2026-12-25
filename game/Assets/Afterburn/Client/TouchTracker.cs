using System.Collections.Generic;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>One finger on the screen, in pixels from the top left, like TouchLayout.</summary>
    public readonly struct TouchSample
    {
        public readonly int Id;
        public readonly Vector2 Position;
        public readonly bool Began;
        public readonly bool Ended;

        public TouchSample(int id, Vector2 position, bool began, bool ended)
        {
            Id = id;
            Position = position;
            Began = began;
            Ended = ended;
        }
    }

    /// <summary>
    /// Follows the fingers: one steers, one turns, and each button holds its own. A finger keeps its job until
    /// it lifts, so sliding from one place to another never changes it. It touches no device, so a test can
    /// give it fingers.
    /// </summary>
    public sealed class TouchTracker
    {
        private enum Job { Stick, Look, Button }

        private readonly Dictionary<int, Job> jobs = new Dictionary<int, Job>();
        private readonly Dictionary<int, TouchButton> buttonOf = new Dictionary<int, TouchButton>();
        private readonly Dictionary<int, Vector2> last = new Dictionary<int, Vector2>();
        private readonly HashSet<TouchButton> held = new HashSet<TouchButton>();
        private readonly Dictionary<TouchButton, int> presses = new Dictionary<TouchButton, int>();
        private int stickFinger = -1;
        private int lookFinger = -1;
        private Vector2 stickOrigin;
        private Vector2 lookPixels;

        /// <summary>X is right and Y is forward, each from -1 to 1 and at most 1 long.</summary>
        public Vector2 Stick { get; private set; }

        /// <summary>Where the stick finger began, or null when none steers. For drawing.</summary>
        public Vector2? StickBegan => stickFinger >= 0 ? stickOrigin : (Vector2?)null;

        /// <summary>Where the stick finger is now.</summary>
        public Vector2 StickAt { get; private set; }

        public bool IsHeld(TouchButton button) => held.Contains(button);

        /// <summary>Whether any finger is on the screen.</summary>
        public bool Touching => jobs.Count > 0;

        /// <summary>Call once per frame with every finger on the screen, including those that just lifted.</summary>
        public void Update(IEnumerable<TouchSample> fingers, TouchLayout layout)
        {
            foreach (var finger in fingers)
            {
                if (finger.Began && !jobs.ContainsKey(finger.Id))
                    Begin(finger, layout);
                if (!jobs.TryGetValue(finger.Id, out var job))
                    continue;
                var before = last.TryGetValue(finger.Id, out var previous) ? previous : finger.Position;
                last[finger.Id] = finger.Position;
                if (job == Job.Look)
                    // Up on the screen is up for the mouse too, which is the other way round in the drawing.
                    lookPixels += new Vector2(finger.Position.x - before.x, before.y - finger.Position.y);
                else if (job == Job.Stick)
                {
                    StickAt = finger.Position;
                    var push = (finger.Position - stickOrigin) / layout.StickRadius;
                    var stick = new Vector2(push.x, -push.y);
                    Stick = stick.sqrMagnitude > 1f ? stick.normalized : stick;
                }
                if (finger.Ended)
                    End(finger.Id);
            }
        }

        /// <summary>True once for each press of the button, however many frames pass before it is asked.</summary>
        public bool TakePress(TouchButton button)
        {
            if (!presses.TryGetValue(button, out var waiting) || waiting == 0)
                return false;
            presses[button] = waiting - 1;
            return true;
        }

        /// <summary>The way the Ship is to turn since the last call, in pixels like a mouse moved by it.</summary>
        public Vector2 TakeLook()
        {
            var taken = lookPixels;
            lookPixels = Vector2.zero;
            return taken;
        }

        private void Begin(in TouchSample finger, TouchLayout layout)
        {
            var button = layout.ButtonAt(finger.Position);
            if (button is TouchButton pressed)
            {
                jobs[finger.Id] = Job.Button;
                buttonOf[finger.Id] = pressed;
                held.Add(pressed);
                presses[pressed] = (presses.TryGetValue(pressed, out var waiting) ? waiting : 0) + 1;
            }
            else if (layout.StickZone.Contains(finger.Position) && stickFinger < 0)
            {
                jobs[finger.Id] = Job.Stick;
                (stickFinger, stickOrigin, StickAt) = (finger.Id, finger.Position, finger.Position);
            }
            else if (layout.LookZone.Contains(finger.Position) && lookFinger < 0)
            {
                jobs[finger.Id] = Job.Look;
                lookFinger = finger.Id;
            }
            else
                return;
            last[finger.Id] = finger.Position;
        }

        private void End(int id)
        {
            switch (jobs[id])
            {
                case Job.Stick:
                    (stickFinger, Stick) = (-1, Vector2.zero);
                    break;
                case Job.Look:
                    lookFinger = -1;
                    break;
                default:
                    held.Remove(buttonOf[id]);
                    buttonOf.Remove(id);
                    break;
            }
            jobs.Remove(id);
            last.Remove(id);
        }
    }
}
