using System;

namespace Afterburn.Rules
{
    /// <summary>
    /// One thing that a player can adjust while flying: how far it goes, and which values of the game it moves.
    /// FlightSliders has them all.
    /// </summary>
    public sealed class FlightSlider
    {
        private const float Whole = 100f;

        private readonly Func<GameTuningData, float> read;
        private readonly Action<GameTuningData, float> write;
        private readonly float step;

        private FlightSlider(
            float least, float most, float step, Func<GameTuningData, float> read, Action<GameTuningData, float> write)
        {
            Least = least;
            Most = most;
            this.step = step;
            this.read = read;
            this.write = write;
        }

        /// <summary>One value in the game's tuning.</summary>
        internal delegate ref float Field(GameTuningData tuning);

        public float Least { get; }

        public float Most { get; }

        /// <summary>Where the slider is when nobody touched it.</summary>
        public float Original(GameTuningData originals) => read(originals);

        /// <summary>Whether this is as near to the original value as the slider can get.</summary>
        public bool IsOriginal(float value, GameTuningData originals) => value == Fit(Original(originals));

        public bool Allows(float value) => value >= Least && value <= Most;

        /// <summary>The nearest value that the slider can have.</summary>
        public float Fit(float value) =>
            Math.Clamp(Least + MathF.Round((value - Least) / step) * step, Least, Most);

        /// <summary>A value of the game itself.</summary>
        /// <param name="inProportion">These change by the same factor.</param>
        internal static FlightSlider Value(
            float least, float most, float step, Field field, params Field[] inProportion) => new FlightSlider(
            least, most, step, tuning => field(tuning), (tuning, value) =>
            {
                Multiply(tuning, value / field(tuning), inProportion);
                field(tuning) = value;
            });

        /// <summary>A share of the game from 0 to 1, in percent.</summary>
        internal static FlightSlider Share(float least, float most, float step, Field field) => new FlightSlider(
            least, most, step, tuning => field(tuning) * Whole, (tuning, percent) => field(tuning) = percent / Whole);

        /// <summary>In percent of the original values, all of them together.</summary>
        internal static FlightSlider Sensitivity(float least, float most, float step, params Field[] fields) =>
            Sensitivity(least, most, step, (tuning, factor) => Multiply(tuning, factor, fields));

        /// <param name="scale">Gets 1 for the original values, 2 for twice as sensitive.</param>
        internal static FlightSlider Sensitivity(
            float least, float most, float step, Action<GameTuningData, float> scale) => new FlightSlider(
            least, most, step, _ => Whole, (tuning, percent) => scale(tuning, percent / Whole));

        /// <param name="tuning">Has the original values.</param>
        internal void Write(GameTuningData tuning, float value) => write(tuning, value);

        private static void Multiply(GameTuningData tuning, float factor, Field[] fields)
        {
            foreach (var field in fields)
                field(tuning) *= factor;
        }
    }
}
