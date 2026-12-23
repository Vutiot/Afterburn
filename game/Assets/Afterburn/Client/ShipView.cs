using Afterburn.Sim;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>
    /// What the player sees of a Ship. It glides between the last two ticks, so movement stays
    /// smooth at any frame rate. It has no physics and never affects the simulation.
    /// </summary>
    public sealed class ShipView : MonoBehaviour
    {
        private Vector3 previousPosition;
        private Vector3 currentPosition;
        private Quaternion previousRotation;
        private Quaternion currentRotation;

        public void Place(ShipBody ship)
        {
            Record(ship);
            Record(ship);
            Show(1f);
        }

        /// <summary>Call after every tick.</summary>
        public void Record(ShipBody ship)
        {
            previousPosition = currentPosition;
            previousRotation = currentRotation;
            currentPosition = ship.Position;
            currentRotation = ship.Rotation;
        }

        /// <param name="blend">0 shows the previous tick, 1 the latest one.</param>
        public void Show(float blend) => transform.SetPositionAndRotation(
            Vector3.Lerp(previousPosition, currentPosition, blend),
            Quaternion.Slerp(previousRotation, currentRotation, blend));
    }
}
