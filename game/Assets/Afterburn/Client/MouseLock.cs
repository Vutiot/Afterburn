using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>
    /// Holds the mouse in the game, so that it can steer without a pointer. Tests use another one, because Unity
    /// never holds it without a window.
    /// </summary>
    public class MouseLock
    {
        public virtual bool On
        {
            get => Cursor.lockState == CursorLockMode.Locked;
            set => Cursor.lockState = value ? CursorLockMode.Locked : CursorLockMode.None;
        }
    }
}
