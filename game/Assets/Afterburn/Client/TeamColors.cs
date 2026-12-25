using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>The colour of each team: orange, blue, green and violet. Teams beyond these start again.</summary>
    public static class TeamColors
    {
        private static readonly Color[] All =
        {
            new Color(1f, 0.55f, 0.1f), new Color(0.3f, 0.65f, 1f), new Color(0.35f, 0.9f, 0.4f), new Color(0.75f, 0.45f, 1f),
        };

        public static Color Of(int team) => All[team % All.Length];
    }
}
