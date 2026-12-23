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

        public void Snap(Transform target, CameraTuning tuning)
        {
            heading = target.forward;
            Apply(target, tuning);
        }

        public void Follow(Transform target, CameraTuning tuning, float seconds)
        {
            // Exponential smoothing gives the same movement at any frame rate.
            var blend = 1f - Mathf.Exp(-tuning.FollowResponse * seconds);
            heading = Vector3.Slerp(heading, target.forward, blend).normalized;
            Apply(target, tuning);
        }

        private void Apply(Transform target, CameraTuning tuning)
        {
            if (view == null)
                view = GetComponent<Camera>();
            view.fieldOfView = tuning.FieldOfView;

            var position = target.position - heading * tuning.Distance + Vector3.up * tuning.Height;
            var lookAt = target.position + heading * tuning.LookAhead;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(lookAt - position, Vector3.up));
        }
    }
}
