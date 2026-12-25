using System.Collections.Generic;
using Afterburn.Net;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>What everyone sees of the Force Fields and the hooks. It never affects the simulation.</summary>
    public sealed class PowerEffects : MonoBehaviour
    {
        /// <summary>Inactive. Every Force Field is a copy of it.</summary>
        [SerializeField] private Explosion field;

        /// <summary>Inactive. Every player gets a copy of it.</summary>
        [SerializeField] private LineRenderer rope;

        private readonly List<LineRenderer> ropes = new List<LineRenderer>();
        private float[] secondsLeft = { };

        /// <summary>Call once per frame, after the Ships have moved.</summary>
        /// <param name="range">Of a Force Field, in metres.</param>
        public void Show(IReadOnlyList<ShipState> ships, IReadOnlyList<ShipView> views, float range)
        {
            if (secondsLeft.Length != ships.Count)
                secondsLeft = new float[ships.Count];
            for (var player = 0; player < ships.Count; player++)
            {
                // The cooldown only goes up when somebody uses it.
                if (ships[player].ForceFieldSecondsLeft > secondsLeft[player])
                    Burst(views[player].transform, range);
                secondsLeft[player] = ships[player].ForceFieldSecondsLeft;

                if (ropes.Count <= player)
                    ropes.Add(Instantiate(rope, transform));
                var held = ships[player].Held;
                ropes[player].gameObject.SetActive(held != null);
                if (held is int other)
                {
                    ropes[player].SetPosition(0, views[player].transform.position);
                    ropes[player].SetPosition(1, views[other].transform.position);
                }
            }
        }

        private void Burst(Transform ship, float range)
        {
            // Not a child of the Ship: hidden with it, the effect would go on when the Ship returns.
            var burst = Instantiate(field, ship.position, Quaternion.identity, transform);
            burst.Around = ship;
            burst.Width = 2f * range;
            burst.gameObject.SetActive(true);
        }
    }
}
