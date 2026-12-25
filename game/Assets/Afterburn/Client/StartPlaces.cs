using System.Collections.Generic;
using System.Linq;
using Afterburn.Sim;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>Where each player starts in an arena, never two at the same place.</summary>
    public static class StartPlaces
    {
        /// <param name="starts">
        /// Of the arena. A team without its own uses another one in turn, so that teams 2 and 3 do not all start
        /// together at the first marker.
        /// </param>
        /// <param name="teams">The team of each player.</param>
        /// <param name="spacing">In metres, between players who start at the same marker.</param>
        /// <returns>One per player.</returns>
        public static Pose[] For(IEnumerable<TeamStart> starts, IReadOnlyList<int> teams, float spacing)
        {
            var markers = starts.OrderBy(start => start.TeamId).ToArray();
            var chosen = teams
                .Select(team => markers.FirstOrDefault(marker => marker.TeamId == team) ?? markers[team % markers.Length]).ToArray();
            return chosen.Select((marker, player) =>
            {
                var place = marker.transform;
                var sharing = chosen.Count(other => other == marker);
                // Around the marker, so that nobody is nearer to anything.
                var side = chosen.Take(player).Count(other => other == marker) - (sharing - 1) / 2f;
                return new Pose(place.position + place.right * (side * spacing), place.rotation);
            }).ToArray();
        }
    }
}
