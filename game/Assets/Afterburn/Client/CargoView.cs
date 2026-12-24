using Afterburn.Net;
using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>
    /// The Cargo, floating or under its Carrier, and the place where it must go once somebody has found it. It has
    /// no physics and never affects the simulation.
    /// </summary>
    public sealed class CargoView : MonoBehaviour
    {
        [SerializeField] private Transform crate;

        /// <summary>One metre wide. It gets as large as the place that counts.</summary>
        [SerializeField] private Transform goal;

        /// <summary>In degrees per second, while nobody holds it.</summary>
        [SerializeField] private float spin = 40f;

        /// <summary>From the middle of the Carrier, in metres along its own axes.</summary>
        [SerializeField] private Vector3 carriedPlace = new Vector3(0f, -1.3f, -0.3f);
        [SerializeField] private float carriedSize = 0.4f;

        private float turned;

        /// <summary>Call once per frame, after the Ships have moved.</summary>
        /// <param name="carrier">The Ship of the Carrier as it is shown now, or null.</param>
        public void Show(RoundView round, Transform carrier, RoundTuning tuning, float seconds)
        {
            var hunt = round != null && round.Phase == RoundPhase.Hunt;
            crate.gameObject.SetActive(hunt);
            goal.gameObject.SetActive(hunt && round.Found);
            if (!hunt)
                return;
            goal.position = round.PointB;
            goal.localScale = 2f * tuning.DeliveryDistance * Vector3.one;
            if (carrier != null)
            {
                crate.SetPositionAndRotation(carrier.TransformPoint(carriedPlace), carrier.rotation);
                crate.localScale = carriedSize * Vector3.one;
                return;
            }
            turned = Mathf.Repeat(turned + spin * seconds, 360f);
            crate.SetPositionAndRotation(round.Cargo, Quaternion.Euler(0f, turned, 0f));
            crate.localScale = Vector3.one;
        }
    }
}
