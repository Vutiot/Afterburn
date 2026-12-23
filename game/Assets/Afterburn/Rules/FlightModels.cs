using System.Collections.Generic;

namespace Afterburn.Rules
{
    /// <summary>
    /// Finds the code of a flight model. To remove an experiment, delete its file, its name in FlightModel
    /// and its values in GameTuningData.
    /// </summary>
    public static class FlightModels
    {
        // In the order of FlightModel.
        private static readonly IFlightModel[] Models =
        {
            new HoverFlight(), new SixAxisFlight(), new RocketFlight(), new GripDriftFlight(),
        };

        public static IReadOnlyList<IFlightModel> All => Models;

        public static IFlightModel Of(FlightModel model) => Models[(int)model];
    }
}
