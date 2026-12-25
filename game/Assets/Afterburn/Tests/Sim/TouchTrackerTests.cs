using System.Linq;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;

namespace Afterburn.Sim.Tests
{
    /// <summary>The fingers on a phone: one steers, one turns, and each button works alone.</summary>
    public sealed class TouchTrackerTests
    {
        private static readonly Vector2 Screen = new Vector2(1920f, 1080f);
        private static readonly TouchLayout Layout = new TouchLayout(Screen);

        private static TouchSample Down(int id, Vector2 at) => new TouchSample(id, at, true, false);

        private static TouchSample Move(int id, Vector2 at) => new TouchSample(id, at, false, false);

        private static TouchSample Up(int id, Vector2 at) => new TouchSample(id, at, false, true);

        [Test]
        public void EveryButtonHasItsOwnPlaceInsideTheScreen()
        {
            var places = TouchLayout.Buttons.Select(Layout.PlaceOf).ToArray();
            foreach (var place in places)
            {
                Assert.That(place.xMin, Is.GreaterThanOrEqualTo(0f));
                Assert.That(place.yMin, Is.GreaterThanOrEqualTo(0f));
                Assert.That(place.xMax, Is.LessThanOrEqualTo(Screen.x));
                Assert.That(place.yMax, Is.LessThanOrEqualTo(Screen.y));
            }
            for (var a = 0; a < places.Length; a++)
            {
                for (var b = a + 1; b < places.Length; b++)
                    Assert.That(places[a].Overlaps(places[b]), Is.False, $"{TouchLayout.Buttons[a]} and {TouchLayout.Buttons[b]}");
            }
        }

        [Test]
        public void ThePlaceOfAButtonFindsTheButton([ValueSource(typeof(TouchLayout), nameof(TouchLayout.Buttons))] TouchButton button) =>
            Assert.That(Layout.ButtonAt(Layout.PlaceOf(button).center), Is.EqualTo(button));

        [Test]
        public void ADragOnTheLeftSteersAndStopsWhenTheFingerLifts()
        {
            var tracker = new TouchTracker();
            var start = new Vector2(300f, 700f);
            tracker.Update(new[] { Down(1, start) }, Layout);
            Assert.That(tracker.Stick, Is.EqualTo(Vector2.zero));
            // Up on the screen is forward.
            tracker.Update(new[] { Move(1, start + new Vector2(0f, -Layout.StickRadius / 2f)) }, Layout);
            Assert.That(tracker.Stick.y, Is.EqualTo(0.5f).Within(0.001f));
            tracker.Update(new[] { Move(1, start + new Vector2(10000f, 0f)) }, Layout);
            Assert.That(tracker.Stick.magnitude, Is.EqualTo(1f).Within(0.001f));
            tracker.Update(new[] { Up(1, start) }, Layout);
            Assert.That(tracker.Stick, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void ADragOnTheRightTurnsTheShipLikeAMouse()
        {
            var tracker = new TouchTracker();
            tracker.Update(new[] { Down(1, new Vector2(1200f, 400f)) }, Layout);
            tracker.Update(new[] { Move(1, new Vector2(1230f, 380f)) }, Layout);
            var look = tracker.TakeLook();
            Assert.That(look, Is.EqualTo(new Vector2(30f, 20f)));
            Assert.That(tracker.TakeLook(), Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void AFingerKeepsItsJobWhenItSlidesAcrossTheScreen()
        {
            var tracker = new TouchTracker();
            tracker.Update(new[] { Down(1, new Vector2(300f, 700f)) }, Layout);
            tracker.Update(new[] { Move(1, new Vector2(1800f, 700f)) }, Layout);
            Assert.That(tracker.TakeLook(), Is.EqualTo(Vector2.zero));
            Assert.That(tracker.Stick.x, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void TwoFingersSteerAndTurnTogether()
        {
            var tracker = new TouchTracker();
            tracker.Update(new[] { Down(1, new Vector2(300f, 700f)), Down(2, new Vector2(1200f, 400f)) }, Layout);
            tracker.Update(new[] { Move(1, new Vector2(300f, 600f)), Move(2, new Vector2(1210f, 400f)) }, Layout);
            Assert.That(tracker.Stick.y, Is.GreaterThan(0f));
            Assert.That(tracker.TakeLook().x, Is.EqualTo(10f));
        }

        [Test]
        public void AButtonPressCountsOnceAndAHeldButtonStaysHeld()
        {
            var tracker = new TouchTracker();
            var dash = Layout.PlaceOf(TouchButton.Dash).center;
            tracker.Update(new[] { Down(1, dash) }, Layout);
            tracker.Update(new[] { Move(1, dash) }, Layout);
            Assert.That(tracker.IsHeld(TouchButton.Dash));
            Assert.That(tracker.TakePress(TouchButton.Dash), Is.True);
            Assert.That(tracker.TakePress(TouchButton.Dash), Is.False);
            tracker.Update(new[] { Up(1, dash) }, Layout);
            Assert.That(tracker.IsHeld(TouchButton.Dash), Is.False);
        }

        [Test]
        public void APressBetweenTwoReadsIsNotLost()
        {
            var tracker = new TouchTracker();
            var flip = Layout.PlaceOf(TouchButton.Flip).center;
            tracker.Update(new[] { Down(1, flip) }, Layout);
            tracker.Update(new[] { Up(1, flip) }, Layout);
            tracker.Update(new[] { Down(2, flip) }, Layout);
            tracker.Update(new[] { Up(2, flip) }, Layout);
            Assert.That(tracker.TakePress(TouchButton.Flip), Is.True);
            Assert.That(tracker.TakePress(TouchButton.Flip), Is.True);
            Assert.That(tracker.TakePress(TouchButton.Flip), Is.False);
        }

        [Test]
        public void AButtonDoesNotSteerOrTurn()
        {
            var tracker = new TouchTracker();
            var grapple = Layout.PlaceOf(TouchButton.Grapple).center;
            tracker.Update(new[] { Down(1, grapple) }, Layout);
            tracker.Update(new[] { Move(1, grapple + new Vector2(0f, -200f)) }, Layout);
            Assert.That(tracker.TakeLook(), Is.EqualTo(Vector2.zero));
            Assert.That(tracker.Stick, Is.EqualTo(Vector2.zero));
        }

        [TestCase(TouchButton.Flip, FlightModel.Rocket, false, true)]
        [TestCase(TouchButton.Flip, FlightModel.GripDrift, true, false)]
        [TestCase(TouchButton.ForceField, FlightModel.GripDrift, true, true)]
        [TestCase(TouchButton.ForceField, FlightModel.Rocket, false, false)]
        [TestCase(TouchButton.Grapple, FlightModel.GripDrift, true, true)]
        [TestCase(TouchButton.Grapple, FlightModel.Rocket, false, false)]
        [TestCase(TouchButton.DropCargo, FlightModel.GripDrift, true, true)]
        [TestCase(TouchButton.DropCargo, FlightModel.Rocket, false, false)]
        [TestCase(TouchButton.Dash, FlightModel.GripDrift, false, true)]
        public void OnlyButtonsThatDoSomethingAreOffered(TouchButton button, FlightModel model, bool inMatch, bool offered)
        {
            var layout = new TouchLayout(Screen, model, inMatch);
            Assert.That(layout.Offered.Contains(button), Is.EqualTo(offered));
            Assert.That(layout.ButtonAt(layout.PlaceOf(button).center) == button, Is.EqualTo(offered));
        }
    }
}
