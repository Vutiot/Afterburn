using System;
using System.Linq;

namespace Afterburn.Rules
{
    /// <summary>
    /// What the players adjusted, for each flight model on its own. It never changes: With gives another one. It
    /// only holds what a slider can have. What nobody touched is not in it, and so it follows the game's tuning.
    /// </summary>
    public sealed class FlightSettings : IEquatable<FlightSettings>
    {
        public static readonly FlightSettings None =
            new FlightSettings(new float?[FlightModels.All.Count * FlightSliders.All.Count]);

        private readonly float?[] values;

        private FlightSettings(float?[] values) => this.values = values;

        /// <summary>Null when nobody touched it.</summary>
        public float? Of(FlightModel model, FlightSetting setting) => values[PlaceOf(model, setting)];

        /// <summary>The same with one other value, or with the original again for null.</summary>
        public FlightSettings With(FlightModel model, FlightSetting setting, float? value)
        {
            var slider = FlightSliders.Of(model, setting);
            var changed = (float?[])values.Clone();
            changed[PlaceOf(model, setting)] =
                slider != null && value is float wanted && !float.IsNaN(wanted) ? slider.Fit(wanted) : (float?)null;
            return new FlightSettings(changed);
        }

        /// <summary>The same, with the originals again for one flight model.</summary>
        public FlightSettings Without(FlightModel model) =>
            FlightSliders.All.Aggregate(this, (settings, setting) => settings.With(model, setting, null));

        /// <summary>The same, without what is the original anyway. That follows the game's tuning again.</summary>
        public FlightSettings WithoutOriginals(GameTuningData originals)
        {
            var changed = this;
            foreach (var model in FlightModels.Offered)
            {
                foreach (var setting in FlightSliders.All)
                {
                    if (Of(model, setting) is float value
                        && FlightSliders.Of(model, setting).IsOriginal(value, originals))
                    {
                        changed = changed.With(model, setting, null);
                    }
                }
            }
            return changed;
        }

        /// <summary>Changes the tuning for a flight in this model.</summary>
        /// <param name="tuning">Has the original values.</param>
        public void ApplyTo(GameTuningData tuning, FlightModel model)
        {
            foreach (var setting in FlightSliders.All)
            {
                if (Of(model, setting) is float value)
                    FlightSliders.Of(model, setting).Write(tuning, value);
            }
            // Otherwise the limit would cut a Dash at the cruise speed.
            var faster = (Of(model, FlightSetting.DashSpeed) ?? Of(model, FlightSetting.CruiseSpeed)) != null;
            if (faster && tuning.SpeedLimit > 0f)
            {
                tuning.SpeedLimit = MathF.Max(
                    tuning.SpeedLimit, FlightModels.Of(model).Tuning(tuning).MaxSpeed + tuning.Dash.Speed);
            }
        }

        public bool Equals(FlightSettings other) =>
            ReferenceEquals(this, other) || other != null && values.SequenceEqual(other.values);

        public override bool Equals(object obj) => Equals(obj as FlightSettings);

        public override int GetHashCode() => values.Aggregate(0, HashCode.Combine);

        private static int PlaceOf(FlightModel model, FlightSetting setting) =>
            (int)model * FlightSliders.All.Count + (int)setting;
    }
}
