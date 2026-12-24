using System;
using System.Collections.Generic;

namespace Afterburn.Rules
{
    /// <summary>
    /// Finds the code of a flight model, and knows which ones a player can choose. To remove an experiment,
    /// delete its file, its name in FlightModel and its values in GameTuningData.
    /// </summary>
    public static class FlightModels
    {
        // In the order of FlightModel.
        private static readonly IFlightModel[] Models =
        {
            new HoverFlight(), new SixAxisFlight(), new RocketFlight(), new GripDriftFlight(),
        };

        private static readonly FlightModel[] Choices = { FlightModel.Hover, FlightModel.Rocket, FlightModel.GripDrift };

        /// <summary>The one Al prefers. A flight starts with it.</summary>
        public const FlightModel Reference = FlightModel.GripDrift;

        public static IReadOnlyList<IFlightModel> All => Models;

        /// <summary>What a player can choose, in order. The others only keep their code and their tests.</summary>
        public static IReadOnlyList<FlightModel> Offered => Choices;

        public static IFlightModel Of(FlightModel model) => Models[(int)model];

        /// <summary>Its place among those offered, or -1.</summary>
        public static int PlaceOf(FlightModel model) => Array.IndexOf(Choices, model);

        /// <summary>The one offered this many places further, starting again at the end.</summary>
        public static FlightModel Further(FlightModel model, int places)
        {
            var count = Choices.Length;
            return Choices[((PlaceOf(model) + places) % count + count) % count];
        }
    }
}
