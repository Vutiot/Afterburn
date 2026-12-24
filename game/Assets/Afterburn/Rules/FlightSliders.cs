using System;
using System.Collections.Generic;
using System.Linq;

namespace Afterburn.Rules
{
    /// <summary>What a player can adjust while flying, for each flight model on its own.</summary>
    public enum FlightSetting
    {
        DashSpeed,
        CruiseSpeed,
        Acceleration,
        DriftSensitivity,
        TurnSensitivity,
        Gravity,
        DashKept,
    }

    /// <summary>
    /// The one place that tells which values of the game each slider moves in each flight model, and how far.
    /// Any combination has to pass FindProblem and has to be possible to fly. FlightSettings takes care of the
    /// SpeedLimit, which follows.
    /// </summary>
    public static class FlightSliders
    {
        private static readonly FlightSetting[] Settings = (FlightSetting[])Enum.GetValues(typeof(FlightSetting));

        private static readonly FlightSlider[][] Sliders = Enum.GetValues(typeof(FlightModel)).Cast<FlightModel>()
            .Select(model => Settings.Select(setting => Define(model, setting)).ToArray()).ToArray();

        /// <summary>In the order in which a player sees them.</summary>
        public static IReadOnlyList<FlightSetting> All => Settings;

        /// <summary>Null when this flight model has nothing that the slider could move.</summary>
        public static FlightSlider Of(FlightModel model, FlightSetting setting) => Sliders[(int)model][(int)setting];

        private static FlightSlider Define(FlightModel model, FlightSetting setting) => (model, setting) switch
        {
            // Nobody can fly it now.
            (FlightModel.SixAxis, _) => null,

            (_, FlightSetting.DashSpeed) => FlightSlider.Value(40f, 220f, 5f, tuning => ref tuning.Dash.Speed),

            (FlightModel.Hover, FlightSetting.CruiseSpeed) => Cruise(tuning => ref tuning.Flight.MaxSpeed),
            (FlightModel.Rocket, FlightSetting.CruiseSpeed) => Cruise(tuning => ref tuning.Rocket.MaxSpeed),
            (FlightModel.GripDrift, FlightSetting.CruiseSpeed) => Cruise(tuning => ref tuning.GripDrift.MaxSpeed),

            // At the least, Rocket still climbs against the strongest gravity, and GripDrift still reaches the
            // highest cruise speed although it coasts.
            (FlightModel.Hover, FlightSetting.Acceleration) =>
                FlightSlider.Value(150f, 1200f, 25f, tuning => ref tuning.Flight.Acceleration),
            (FlightModel.Rocket, FlightSetting.Acceleration) =>
                FlightSlider.Value(80f, 300f, 5f, tuning => ref tuning.Rocket.ForwardThrust),
            (FlightModel.GripDrift, FlightSetting.Acceleration) =>
                FlightSlider.Value(100f, 350f, 5f, tuning => ref tuning.GripDrift.Thrust),

            // Twice as sensitive: the slide lasts twice as long, and the nose gains twice as much on a turn
            // without a drift.
            (FlightModel.GripDrift, FlightSetting.DriftSensitivity) =>
                FlightSlider.Sensitivity(25f, 250f, 5f, (tuning, factor) =>
                {
                    tuning.GripDrift.DriftGripSeconds *= factor;
                    tuning.GripDrift.DriftTurn = 1f + (tuning.GripDrift.DriftTurn - 1f) * factor;
                }),
            (_, FlightSetting.DriftSensitivity) => null,

            // Everything that makes a turn faster, so that a turn keeps its shape.
            (FlightModel.Hover, FlightSetting.TurnSensitivity) => Turning(
                tuning => ref tuning.Flight.YawSpeed, tuning => ref tuning.Flight.PitchSpeed,
                tuning => ref tuning.Flight.TurnAcceleration),
            (FlightModel.Rocket, FlightSetting.TurnSensitivity) => Turning(
                tuning => ref tuning.Rocket.YawAcceleration, tuning => ref tuning.Rocket.PitchAcceleration,
                tuning => ref tuning.Rocket.RollAcceleration, tuning => ref tuning.Rocket.MaxTurnSpeed),
            // A turn costs speed: the square of how fast the nose turns, times GripSeconds. With as much more grip a
            // faster turn costs what the original costs. A slower one costs less anyway, and less grip would only
            // make the Ship slide.
            (FlightModel.GripDrift, FlightSetting.TurnSensitivity) =>
                FlightSlider.Sensitivity(50f, 200f, 5f, (tuning, factor) =>
                {
                    tuning.GripDrift.YawSpeed *= factor;
                    tuning.GripDrift.PitchSpeed *= factor;
                    tuning.Controls.MouseDegreesPerPixel *= factor;
                    tuning.GripDrift.GripSeconds /= MathF.Max(1f, factor * factor);
                }),

            // A Rocket also falls with its Engines on, as soon as it stops pushing.
            (FlightModel.Rocket, FlightSetting.Gravity) =>
                Fall(tuning => ref tuning.Flight.Gravity, tuning => ref tuning.Rocket.GravityWithEngines),
            (_, FlightSetting.Gravity) => Fall(tuning => ref tuning.Flight.Gravity),

            (FlightModel.Hover, FlightSetting.DashKept) => Kept(tuning => ref tuning.Flight.DashKept),
            (FlightModel.Rocket, FlightSetting.DashKept) => Kept(tuning => ref tuning.Rocket.DashKept),
            (FlightModel.GripDrift, FlightSetting.DashKept) => Kept(tuning => ref tuning.GripDrift.DashKept),

            _ => throw new ArgumentOutOfRangeException(nameof(model)),
        };

        /// <summary>
        /// Above the BestTurnSpeed of GripDrift, and below the speed where a Ship stops being supersonic: only a
        /// Dash may make it so.
        /// </summary>
        private static FlightSlider Cruise(FlightSlider.Field maxSpeed) => FlightSlider.Value(50f, 150f, 5f, maxSpeed);

        /// <summary>The mouse too: the same movement of it turns the Ship further.</summary>
        private static FlightSlider Turning(params FlightSlider.Field[] fields) => FlightSlider.Sensitivity(
            50f, 200f, 5f, fields.Append(tuning => ref tuning.Controls.MouseDegreesPerPixel).ToArray());

        private static FlightSlider Fall(FlightSlider.Field gravity, params FlightSlider.Field[] inProportion) =>
            FlightSlider.Value(10f, 100f, 5f, gravity, inProportion);

        private static FlightSlider Kept(FlightSlider.Field dashKept) => FlightSlider.Share(0f, 100f, 5f, dashKept);
    }
}
