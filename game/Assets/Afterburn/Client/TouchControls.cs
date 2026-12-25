using System;
using System.Collections.Generic;
using Afterburn.Rules;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Afterburn.Client
{
    /// <summary>
    /// The fingers on a phone or a tablet, as the same things a controller gives: a stick to steer, a drag to
    /// turn, and buttons. Draws its own sticks and buttons while it lives.
    /// </summary>
    public sealed class TouchControls : IDisposable
    {
        /// <summary>A drag of this many pixels turns as much as this many pixels of mouse.</summary>
        public const float LookScale = 1.5f;

        private readonly TouchTracker tracker = new TouchTracker();
        private readonly GameObject drawer;
        private int updatedInFrame = -1;

        public TouchControls()
        {
            EnhancedTouchSupport.Enable();
            drawer = new GameObject("Touch controls") { hideFlags = HideFlags.HideAndDontSave };
            drawer.AddComponent<TouchHud>().Show(this);
        }

        /// <summary>What the Ship flies with now, which decides the buttons.</summary>
        public FlightModel Model { private get; set; } = FlightModels.Reference;

        public bool InMatch { private get; set; }

        public TouchLayout Layout => new TouchLayout(new Vector2(Screen.width, Screen.height), Model, InMatch);

        public TouchTracker Tracker
        {
            get
            {
                Poll();
                return tracker;
            }
        }

        /// <summary>Reads the fingers once in each frame, however often it is asked.</summary>
        private void Poll()
        {
            if (updatedInFrame == Time.frameCount)
                return;
            updatedInFrame = Time.frameCount;
            var samples = new List<TouchSample>();
            foreach (var touch in Touch.activeTouches)
            {
                var phase = touch.phase;
                var position = touch.screenPosition;
                samples.Add(new TouchSample(
                    touch.finger.index * 1000 + touch.touchId % 1000,
                    new Vector2(position.x, Screen.height - position.y),
                    phase == UnityEngine.InputSystem.TouchPhase.Began,
                    phase == UnityEngine.InputSystem.TouchPhase.Ended
                        || phase == UnityEngine.InputSystem.TouchPhase.Canceled));
            }
            tracker.Update(samples, Layout);
        }

        public void Dispose()
        {
            if (drawer != null)
                UnityEngine.Object.Destroy(drawer);
            EnhancedTouchSupport.Disable();
        }
    }
}
