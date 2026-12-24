using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>
    /// Follows from behind. It never copies the roll of the Ship, so the world's down stays at the bottom of
    /// the screen. Only a loop turns it upside down, because turning it back in the middle would flip the view.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class FollowCamera : MonoBehaviour
    {
        // Closer to straight up or down than this, about 1 degree, the world's up no longer says which way up
        // the view is. Only a loop gets there: a Ship that stays upright stops at HighestSafePitch.
        private const float LeastLevel = 0.02f;

        private Camera view;
        private Vector3 heading;

        // The camera's own up, at a right angle to the heading.
        private Vector3 up;
        private float widening;

        public Camera View => view != null ? view : view = GetComponent<Camera>();

        public void Snap(Transform target, CameraTuning tuning)
        {
            heading = target.forward;
            up = Level(heading).normalized;
            widening = 0f;
            Apply(target, tuning);
        }

        /// <param name="dashing">Widens the view for as long as this is true.</param>
        /// <param name="supersonic">Widens it as well, but less.</param>
        /// <param name="flipping">Keeps the view still while the Ship turns once around itself.</param>
        /// <param name="velocity">Of the Ship, for the flight models that look where it goes.</param>
        public void Follow(
            Transform target, GameTuningData tuning, float seconds, bool dashing,
            Vector3 velocity = default, FlightModel model = FlightModel.Hover, bool supersonic = false,
            bool flipping = false)
        {
            // Exponential smoothing gives the same movement at any frame rate.
            var blend = 1f - Mathf.Exp(-tuning.Camera.FollowResponse * seconds);
            var wanted = flipping
                ? heading : FlightModelLook.ViewDirection(model, target.forward, velocity, tuning.Camera);
            Turn(Vector3.Slerp(heading, wanted, blend).normalized, model == FlightModel.Rocket, tuning.Camera, seconds);
            var wider = dashing ? tuning.DashEffect.FieldOfView : supersonic ? tuning.SupersonicEffect.FieldOfView : 0f;
            widening = Mathf.Lerp(wider, widening, Mathf.Exp(-tuning.DashEffect.Response * seconds));
            Apply(target, tuning.Camera);
        }

        private void Turn(Vector3 newHeading, bool loops, CameraTuning tuning, float seconds)
        {
            var level = Level(newHeading);
            var turned = Quaternion.FromToRotation(heading, newHeading);
            var levelling = tuning.LevelingResponse;
            float tilt;
            if (loops || level.magnitude < LeastLevel)
            {
                // The view turns with the nose and nothing else, straight through the vertical.
                up = Vector3.ProjectOnPlane(turned * up, newHeading).normalized;
                tilt = Tilt(level, up, newHeading);
                // The horizon only becomes level where there is one, and once the loop is over.
                var turnSpeed = Vector3.Angle(heading, newHeading) / Mathf.Max(seconds, Mathf.Epsilon);
                levelling *= level.sqrMagnitude * Mathf.Clamp01(1f - turnSpeed / tuning.LoopTurnSpeed);
            }
            else
            {
                tilt = Tilt(Level(heading), up, heading);
            }
            heading = newHeading;
            if (level.magnitude >= LeastLevel)
                up = Quaternion.AngleAxis(tilt * Mathf.Exp(-levelling * seconds), heading) * level.normalized;
        }

        /// <summary>The up of a level view in this direction. It gets shorter as the direction gets steeper.</summary>
        private static Vector3 Level(Vector3 direction) => Vector3.ProjectOnPlane(Vector3.up, direction);

        /// <summary>How far the view is tilted around its direction, in degrees.</summary>
        private static float Tilt(Vector3 level, Vector3 up, Vector3 direction) =>
            Mathf.Atan2(Vector3.Dot(Vector3.Cross(level, up), direction), Vector3.Dot(level, up)) * Mathf.Rad2Deg;

        private void Apply(Transform target, CameraTuning tuning)
        {
            View.fieldOfView = tuning.FieldOfView + widening;

            // The world's up in a level view, and the same place in the picture in a tilted one.
            var above = heading * heading.y + up * Level(heading).magnitude;
            var position = target.position - heading * tuning.Distance + above * tuning.Height;
            var lookAt = target.position + heading * tuning.LookAhead;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(lookAt - position, up));
        }
    }
}
