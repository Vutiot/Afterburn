using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterburn.Rules
{
    /// <summary>What a match needs to know before it starts: who plays together, and where the Cargo goes.</summary>
    public sealed class MatchPlan
    {
        /// <param name="teams">The team of each player, from 0.</param>
        /// <param name="routes">One for each Round, in this order, and then from the first one again.</param>
        public MatchPlan(IReadOnlyList<int> teams, IReadOnlyList<CargoRoute> routes)
        {
            if (routes.Count == 0)
                throw new ArgumentException("A match needs a place for the Cargo.", nameof(routes));
            (Teams, Routes) = (teams, routes);
        }

        public IReadOnlyList<int> Teams { get; }

        public IReadOnlyList<CargoRoute> Routes { get; }
    }

    /// <summary>Where the Cargo of a Round starts, and where it must go.</summary>
    public readonly struct CargoRoute
    {
        public readonly Vector3 PointA;
        public readonly Vector3 PointB;

        public CargoRoute(Vector3 pointA, Vector3 pointB) => (PointA, PointB) = (pointA, pointB);
    }
}
