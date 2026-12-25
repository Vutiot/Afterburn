using System.Linq;
using Afterburn.Net;
using Afterburn.Rules;
using Afterburn.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterburn.Client
{
    /// <summary>
    /// What the player sees of a Ship. It glides between the last two ticks, so movement stays
    /// smooth at any frame rate, and leans the way its flight model does. It has no physics and never
    /// affects the simulation.
    /// </summary>
    public sealed class ShipView : MonoBehaviour
    {
        [SerializeField] private GameObject engineGlow;

        /// <summary>The bright part of the hull inside the nozzles. None when Engine Glow already holds it.</summary>
        [SerializeField] private Material nozzleMaterial;

        /// <summary>Where a supersonic Ship leaves its trails. The placeholder ship has none.</summary>
        [SerializeField] private Transform[] wingTips = { };
        [SerializeField] private Material supersonicMaterial;

        private Vector3 previousPosition;
        private Vector3 currentPosition;
        private Quaternion previousRotation;
        private Quaternion currentRotation;
        private float turnSpeed;
        private float strafeSpeed;
        private float speed;
        private float thrust;
        private float lean;
        private float flameLength;
        private bool enginesShownOn = true;
        private Flame[] flames;
        private TrailRenderer[] dashTrails;
        private TrailRenderer[] supersonicTrails;

        public void Place(ShipBody ship) => Place(ShipState.Of(ship));

        public void Place(in ShipState ship)
        {
            Record(ship);
            Record(ship);
            lean = 0f;
            Show(1f);
            // Nothing flew from the old place to this one.
            foreach (var trail in GetComponentsInChildren<TrailRenderer>())
                trail.Clear();
        }

        /// <summary>Call after every tick.</summary>
        public void Record(ShipBody ship) => Record(ShipState.Of(ship));

        /// <summary>Call after every tick, or once per frame for a Ship that another PC simulates.</summary>
        public void Record(in ShipState ship)
        {
            previousPosition = currentPosition;
            previousRotation = currentRotation;
            currentPosition = ship.Position;
            currentRotation = ship.Rotation;
            turnSpeed = ship.AngularVelocity.y * Mathf.Rad2Deg;
            strafeSpeed = Vector3.Dot(ship.Velocity, ship.Rotation * Vector3.right);
            speed = ship.Velocity.magnitude;
            thrust = ship.Thrust;
            engineGlow.SetActive(ship.EnginesOn);
            if (ship.EnginesOn != enginesShownOn)
                LightNozzles(ship.EnginesOn);
            enginesShownOn = ship.EnginesOn;
        }

        /// <summary>
        /// Colours the hull, for a team that has no ship model of its own. The nozzles keep their own light.
        /// </summary>
        public void Tint(Color color)
        {
            var tinted = new MaterialPropertyBlock();
            // The names of the colour in the shaders that a ship can use.
            tinted.SetColor("_BaseColor", color);
            tinted.SetColor("_Color", color);
            foreach (var part in GetComponentsInChildren<MeshRenderer>())
            {
                if (part.transform.IsChildOf(engineGlow.transform))
                    continue;
                var materials = part.sharedMaterials;
                for (var slot = 0; slot < materials.Length; slot++)
                {
                    if (materials[slot] != nozzleMaterial)
                        part.SetPropertyBlock(tinted, slot);
                }
            }
        }

        private void LightNozzles(bool on)
        {
            if (nozzleMaterial == null)
                return;
            // On this Ship only: the material itself is shared by all of them.
            var dark = new MaterialPropertyBlock();
            dark.SetColor("_EmissionColor", Color.black);
            foreach (var part in GetComponentsInChildren<MeshRenderer>())
            {
                var materials = part.sharedMaterials;
                for (var slot = 0; slot < materials.Length; slot++)
                {
                    if (materials[slot] == nozzleMaterial)
                        part.SetPropertyBlock(on ? null : dark, slot);
                }
            }
        }

        /// <summary>
        /// Call once per frame. The flames grow with the thrust and burst during a Dash. They disappear
        /// with the Engines.
        /// </summary>
        public void ShowFlames(bool dashing, FlameTuning tuning, float seconds)
        {
            var wanted = dashing ? tuning.DashLength : Mathf.Lerp(tuning.IdleLength, tuning.ThrustLength, thrust);
            flameLength = Mathf.Lerp(wanted, flameLength, Mathf.Exp(-tuning.Response * seconds));
            foreach (var flame in Flames)
                flame.SetLength(flameLength);
        }

        // Found and not set up in the prefab, so every ship model has its own.
        private Flame[] Flames => flames ??= engineGlow.GetComponentsInChildren<MeshRenderer>(includeInactive: true)
            .Where(Flame.IsFlame).Select(part => new Flame(part)).ToArray();

        /// <summary>Leaves a trail behind every flame for as long as this is called with true.</summary>
        public void ShowDash(bool dashing, DashEffectTuning tuning)
        {
            dashTrails ??= Flames.Select(flame =>
                CreateTrail("Dash Trail", flame.Renderer.transform, flame.Renderer.sharedMaterial, Color.white)).ToArray();
            Leave(dashTrails, dashing, tuning.Seconds, tuning.TrailWidth);
        }

        /// <summary>
        /// Leaves a long trail behind every wing tip for as long as this is called with true. Its colour is not
        /// the one of a team.
        /// </summary>
        public void ShowSupersonic(bool supersonic, SupersonicEffectTuning tuning)
        {
            supersonicTrails ??= wingTips.Select(tip =>
                CreateTrail("Supersonic Trail", tip, supersonicMaterial, ScreenDrawing.Supersonic)).ToArray();
            Leave(supersonicTrails, supersonic, tuning.TrailSeconds, tuning.TrailWidth);
        }

        private TrailRenderer CreateTrail(string trailName, Transform place, Material material, Color color)
        {
            var trail = new GameObject(trailName).AddComponent<TrailRenderer>();
            // Not under a flame, which is hidden while the Engines are off.
            trail.transform.SetParent(transform, false);
            trail.transform.position = place.position;
            trail.sharedMaterial = material;
            trail.startColor = color;
            trail.endColor = new Color(color.r, color.g, color.b, 0f);
            trail.endWidth = 0f;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.emitting = false;
            return trail;
        }

        private static void Leave(TrailRenderer[] trails, bool emitting, float seconds, float width)
        {
            foreach (var trail in trails)
            {
                trail.emitting = emitting;
                trail.time = seconds;
                trail.startWidth = width;
            }
        }

        /// <summary>Call once per frame, before Show.</summary>
        public void UpdateLean(GameTuningData tuning, float seconds, FlightModel model = FlightModel.Hover)
        {
            var wanted = FlightModelLook.Lean(model, turnSpeed, strafeSpeed, speed, tuning);
            // Exponential smoothing gives the same movement at any frame rate.
            lean = Mathf.Lerp(wanted, lean, Mathf.Exp(-tuning.Lean.Response * seconds));
        }

        /// <param name="blend">0 shows the previous tick, 1 the latest one.</param>
        public void Show(float blend) => transform.SetPositionAndRotation(
            Vector3.Lerp(previousPosition, currentPosition, blend),
            // Leaning turns around the nose, so the direction the camera follows never changes.
            Quaternion.Slerp(previousRotation, currentRotation, blend) * Quaternion.Euler(0f, 0f, -lean));

        /// <summary>A flame that gets longer backwards while its front stays in the nozzle.</summary>
        private sealed class Flame
        {
            private readonly Transform transform;
            private readonly Vector3 position;
            private readonly Vector3 scale;
            private readonly float front;
            private readonly float length;

            public Flame(MeshRenderer renderer)
            {
                Renderer = renderer;
                transform = renderer.transform;
                position = transform.localPosition;
                scale = transform.localScale;
                front = position.z + renderer.localBounds.max.z * scale.z;
                length = renderer.localBounds.size.z * transform.lossyScale.z;
            }

            public MeshRenderer Renderer { get; }

            /// <summary>The placeholder ship also has flat exhausts in its Engine Glow.</summary>
            public static bool IsFlame(MeshRenderer part)
            {
                var size = Vector3.Scale(part.localBounds.size, part.transform.localScale);
                return size.z > size.x;
            }

            public void SetLength(float metres)
            {
                var stretch = metres / length;
                transform.localScale = new Vector3(scale.x, scale.y, scale.z * stretch);
                transform.localPosition = new Vector3(position.x, position.y, front + (position.z - front) * stretch);
            }
        }
    }
}
