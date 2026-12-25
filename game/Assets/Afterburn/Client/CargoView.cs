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

        /// <summary>A bubble of light around the crate, or around the Ship that carries it.</summary>
        [SerializeField] private Renderer halo;
        [SerializeField] private Material haloInSight;
        [SerializeField] private Material haloThroughWalls;

        /// <summary>
        /// In metres. Not wider than the open space around a hiding place, or it would show on the other side of a wall.
        /// </summary>
        [SerializeField] private float haloWidth = 12f;

        /// <summary>Once found, it is at least this share of its distance wide, to be seen from everywhere.</summary>
        [SerializeField] private float leastHaloShare = 0.05f;

        /// <summary>In degrees per second, while nobody holds it.</summary>
        [SerializeField] private float spin = 40f;

        /// <summary>From the middle of the Carrier, in metres along its own axes.</summary>
        [SerializeField] private Vector3 carriedPlace = new Vector3(0f, -1.3f, -0.3f);
        [SerializeField] private float carriedSize = 0.4f;

        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        private float turned;

        /// <summary>Call once per frame, after the Ships have moved.</summary>
        /// <param name="carrier">The Ship of the Carrier as it is shown now, or null.</param>
        /// <param name="isOwn">Whether the player is the Carrier, who needs no halo in front of the way.</param>
        public void Show(
            RoundView round, Transform carrier, bool isOwn, Vector3 camera, RoundTuning tuning, float seconds)
        {
            var hunt = round != null && round.Phase == RoundPhase.Hunt;
            crate.gameObject.SetActive(hunt);
            goal.gameObject.SetActive(hunt && round.Found);
            halo.gameObject.SetActive(hunt && !isOwn);
            if (!hunt)
                return;
            ShowHalo(round.Found, carrier != null ? carrier.position : round.Cargo, camera);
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

        private void ShowHalo(bool found, Vector3 place, Vector3 camera)
        {
            halo.sharedMaterial = found ? haloThroughWalls : haloInSight;
            var width = found ? Mathf.Max(haloWidth, leastHaloShare * Vector3.Distance(camera, place)) : haloWidth;
            halo.transform.position = place;
            halo.transform.localScale = width * Vector3.one;
        }

        /// <summary>
        /// Whether nothing of the arena is between a place and the camera. Ships do not count, or a player's own
        /// would hide what is right ahead, but clouds do.
        /// </summary>
        public static bool IsInSight(PhysicsScene physics, Vector3 camera, Vector3 place, float furthest)
        {
            var way = camera - place;
            if (way.magnitude > furthest)
                return false;
            var count = physics.Raycast(
                place, way.normalized, Hits, way.magnitude, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (Hits[i].rigidbody == null)
                    return false;
            }
            return true;
        }
    }
}
