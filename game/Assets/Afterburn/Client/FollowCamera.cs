using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>Follows from behind. It never rolls, so the world's down stays at the bottom of the screen.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class FollowCamera : MonoBehaviour
    {
        private Camera view;
        private Vector3 heading;
        private float widening;

        public void Snap(Transform target, CameraTuning tuning)
        {
            heading = target.forward;
            widening = 0f;
            Apply(target, tuning);
        }

        /// <param name="dashing">Widens the view for as long as this is true.</param>
        public void Follow(Transform target, GameTuningData tuning, float seconds, bool dashing)
        {
            // Exponential smoothing gives the same movement at any frame rate.
            var blend = 1f - Mathf.Exp(-tuning.Camera.FollowResponse * seconds);
            heading = Vector3.Slerp(heading, target.forward, blend).normalized;
            widening = Mathf.Lerp(
                dashing ? tuning.DashEffect.FieldOfView : 0f, widening, Mathf.Exp(-tuning.DashEffect.Response * seconds));
            Apply(target, tuning.Camera);
        }

        private void Apply(Transform target, CameraTuning tuning)
        {
            if (view == null)
                view = GetComponent<Camera>();
            view.fieldOfView = tuning.FieldOfView + widening;

            var position = target.position - heading * tuning.Distance + Vector3.up * tuning.Height;
            var lookAt = target.position + heading * tuning.LookAhead;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(lookAt - position, Vector3.up));
        }
    }
}
