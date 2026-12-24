using Afterburn.Net;
using Afterburn.Rules;

namespace Afterburn.Client
{
    /// <summary>
    /// Shows a flight to the player of this PC: every Ship, and around their own the camera and the display. It is
    /// the same alone, for the host of a match and for a player who joined.
    /// </summary>
    public sealed class PilotDisplay
    {
        private readonly FollowCamera camera;
        private readonly FlightStatus status;
        private readonly FlightComparison comparison;
        private readonly TravelMarker travelMarker;

        public PilotDisplay(
            FollowCamera camera, FlightStatus status, FlightComparison comparison, TravelMarker travelMarker)
        {
            this.camera = camera;
            this.status = status;
            this.comparison = comparison;
            this.travelMarker = travelMarker;
        }

        /// <summary>Call once per frame for every Ship.</summary>
        /// <param name="blend">0 shows what the view recorded before the last time, 1 the last one.</param>
        public static void ShowShip(
            ShipView view, in ShipState ship, float blend, GameTuningData values, FlightModel model, float seconds)
        {
            var dashing = HasJustDashed(ship.DashSecondsLeft, values);
            view.UpdateLean(values, seconds, model);
            view.Show(blend);
            view.ShowFlames(dashing, values.Flames, seconds);
            view.ShowDash(dashing, values.DashEffect);
            view.ShowSupersonic(ship.Supersonic, values.SupersonicEffect);
        }

        /// <summary>Call once per frame for the Ship of this player, after ShowShip.</summary>
        public void ShowAround(
            ShipView view, in ShipState ship, GameTuningData values, FlightModel model, float seconds,
            bool mouseCaptured)
        {
            camera.Follow(
                view.transform, values, seconds, HasJustDashed(ship.DashSecondsLeft, values), ship.Velocity, model,
                ship.Supersonic, ship.Flipping);
            var drifting = model == FlightModel.GripDrift ? ship.Drifting : (bool?)null;
            status.Show(ship.EnginesOn, ship.DashSecondsLeft, drifting, ship.Supersonic, values.Display);
            comparison.Show(values, seconds, mouseCaptured);
            travelMarker.Show(camera.View, view.transform.position, ship.Velocity, values.Display);
        }

        /// <summary>The cooldown tells when the last Dash was, so the view needs no memory of its own.</summary>
        private static bool HasJustDashed(float dashSecondsLeft, GameTuningData tuning) =>
            SoloFlight.HasJustDashed(dashSecondsLeft, tuning);
    }
}
