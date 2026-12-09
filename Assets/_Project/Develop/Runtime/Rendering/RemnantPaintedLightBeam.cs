using System.Collections.Generic;
using UnityEngine;

namespace _Project.Develop.Runtime.Rendering
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class RemnantPaintedLightBeam : MonoBehaviour
    {
        internal static readonly List<RemnantPaintedLightBeam> Active = new();
        [Min(0.5f)] public float length = 6f;
        [Range(0.02f, 0.6f)] public float width = 0.2f;
        [ColorUsage(false)] public Color tint = Color.white;
        [Min(0f)] public float density = 0.04f;

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);
    }
}
