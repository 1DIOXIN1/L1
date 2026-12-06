using System.Collections.Generic;
using UnityEngine;

namespace _Project.Develop.Runtime.Rendering
{
    [ExecuteAlways, DisallowMultipleComponent]
    [AddComponentMenu("REMNANT/Rendering/Living Shadow Zone")]
    public sealed class RemnantShadowZone : MonoBehaviour
    {
        internal static readonly List<RemnantShadowZone> ActiveZones = new();
        public Vector3 size = new(6f, 4f, 7f);
        [Range(0f, 1f)] public float intensity = 0.7f;
        [Range(0.05f, 0.9f)] public float edgeFeather = 0.35f;
        [Range(0f, 2f)] public float motionSpeed = 0.22f;
        [Range(0f, 2f)] public float distortionPixels = 0.65f;

        private void OnEnable()
        {
            if (!ActiveZones.Contains(this)) ActiveZones.Add(this);
        }
        private void OnDisable() => ActiveZones.Remove(this);
        private void OnValidate()
        {
            size = Vector3.Max(size, Vector3.one * 0.1f);
        }
        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.16f, 0.4f, 0.85f, 0.08f);
            Gizmos.DrawCube(Vector3.zero, size);
            Gizmos.color = new Color(0.25f, 0.55f, 1f, 0.75f);
            Gizmos.DrawWireCube(Vector3.zero, size);
        }
    }
}
