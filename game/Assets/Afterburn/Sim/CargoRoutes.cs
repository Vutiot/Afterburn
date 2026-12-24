using System;
using System.Collections.Generic;
using System.Linq;
using Afterburn.Rules;

namespace Afterburn.Sim
{
    /// <summary>Which ways the Cargo can go in an arena.</summary>
    public static class CargoRoutes
    {
        /// <summary>
        /// One for each hiding place, in their order. An arena with several Points B always has one near the Cargo,
        /// so the Cargo goes to the furthest one.
        /// </summary>
        /// <returns>None for an arena without a Point A or without a Point B.</returns>
        public static CargoRoute[] Of(IEnumerable<PointA> pointsA, IEnumerable<PointB> pointsB)
        {
            var goals = pointsB.Select(point => point.transform.position).ToArray();
            if (goals.Length == 0)
                return Array.Empty<CargoRoute>();
            return pointsA.Select(point => point.transform.position).Select(start => new CargoRoute(
                start.ToNumerics(),
                goals.OrderByDescending(goal => (goal - start).sqrMagnitude).First().ToNumerics())).ToArray();
        }

        /// <summary>
        /// In another order, so that nobody knows where the Cargo is. Call it before a match and never during one:
        /// the simulation itself has no chance in it (AD-9).
        /// </summary>
        public static CargoRoute[] Shuffled(this IEnumerable<CargoRoute> routes, Random random) =>
            routes.Select(route => (route, place: random.NextDouble())).OrderBy(each => each.place)
                .Select(each => each.route).ToArray();
    }
}
