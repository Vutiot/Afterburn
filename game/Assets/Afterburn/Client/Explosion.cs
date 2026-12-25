using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>A ball of light that grows and fades: fire where a Ship was destroyed, or a Force Field.</summary>
    public sealed class Explosion : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Renderer fire;
        [SerializeField] private float seconds = 0.7f;

        /// <summary>In metres.</summary>
        [SerializeField] private float width = 22f;

        private float age;

        public float Width { set => width = value; }

        /// <summary>It moves with this, and ends early when that disappears. By default it stays where it is.</summary>
        public Transform Around { private get; set; }

        private bool followed;

        /// <summary>After everything has moved.</summary>
        private void LateUpdate()
        {
            if (Around != null && Around.gameObject.activeInHierarchy)
            {
                transform.position = Around.position;
                followed = true;
            }
            else if (followed)
            {
                Destroy(gameObject);
                return;
            }
            age += Time.deltaTime;
            var progress = age / seconds;
            if (progress >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            // Fast at first, and slower as it fades.
            transform.localScale = width * Mathf.Sqrt(progress) * Vector3.one;
            var color = fire.sharedMaterial.GetColor(BaseColor);
            color.a *= 1f - progress;
            var fading = new MaterialPropertyBlock();
            fading.SetColor(BaseColor, color);
            fire.SetPropertyBlock(fading);
        }
    }
}
