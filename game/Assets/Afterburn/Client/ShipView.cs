using System.Linq;
using Afterburn.Rules;
using Afterburn.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterburn.Client
{
    /// <summary>
    /// What the player sees of a Ship. It glides between the last two ticks, so movement stays
    /// smooth at any frame rate, and leans into turns and strafes. It has no physics and never
    /// affects the simulation.
    /// </summary>
    public sealed class ShipView : MonoBehaviour
    {
        [SerializeField] private GameObject engineGlow;

        private Vector3 previousPosition;
        private Vector3 currentPosition;
        private Quaternion previousRotation;
        private Quaternion currentRotation;
        private float turnSpeed;
        private float strafeSpeed;
        private float lean;
        private TrailRenderer[] dashTrails;

        public void Place(ShipBody ship)
        {
            Record(ship);
            Record(ship);
            lean = 0f;
            Show(1f);
        }

        /// <summary>Call after every tick.</summary>
        public void Record(ShipBody ship)
        {
            previousPosition = currentPosition;
            previousRotation = currentRotation;
            currentPosition = ship.Position;
            currentRotation = ship.Rotation;
            turnSpeed = ship.AngularVelocity.y * Mathf.Rad2Deg;
            strafeSpeed = Vector3.Dot(ship.Velocity, ship.Rotation * Vector3.right);
            engineGlow.SetActive(ship.EnginesOn);
        }

        /// <summary>Leaves a trail behind every flame for as long as this is called with true.</summary>
        public void ShowDash(bool dashing, DashEffectTuning tuning)
        {
            // Made from the flames and not set up in the prefab, so every ship model has its own.
            dashTrails ??= engineGlow.GetComponentsInChildren<MeshRenderer>(includeInactive: true)
                .Select(flame => CreateTrail(flame, tuning)).ToArray();
            foreach (var trail in dashTrails)
                trail.emitting = dashing;
        }

        private TrailRenderer CreateTrail(Renderer flame, DashEffectTuning tuning)
        {
            var trail = new GameObject("Dash Trail").AddComponent<TrailRenderer>();
            // Not under the flame, which is hidden while the Engines are off.
            trail.transform.SetParent(transform, false);
            trail.transform.position = flame.transform.position;
            trail.sharedMaterial = flame.sharedMaterial;
            trail.time = tuning.Seconds;
            trail.startWidth = tuning.TrailWidth;
            trail.endWidth = 0f;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.emitting = false;
            return trail;
        }

        /// <summary>Call once per frame, before Show.</summary>
        public void UpdateLean(GameTuningData tuning, float seconds)
        {
            var wanted = turnSpeed / tuning.Flight.YawSpeed * tuning.Lean.TurnAngle
                + strafeSpeed / tuning.Flight.MaxSpeed * tuning.Lean.StrafeAngle;
            var most = Mathf.Max(tuning.Lean.TurnAngle, tuning.Lean.StrafeAngle);
            // Exponential smoothing gives the same movement at any frame rate.
            lean = Mathf.Lerp(Mathf.Clamp(wanted, -most, most), lean, Mathf.Exp(-tuning.Lean.Response * seconds));
        }

        /// <param name="blend">0 shows the previous tick, 1 the latest one.</param>
        public void Show(float blend) => transform.SetPositionAndRotation(
            Vector3.Lerp(previousPosition, currentPosition, blend),
            // Leaning turns around the nose, so the direction the camera follows never changes.
            Quaternion.Slerp(previousRotation, currentRotation, blend) * Quaternion.Euler(0f, 0f, -lean));
    }
}
