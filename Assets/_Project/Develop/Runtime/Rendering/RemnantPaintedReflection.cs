using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace _Project.Develop.Runtime.Rendering
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class RemnantPaintedReflection : MonoBehaviour
    {
        private const int Capacity = 10;
        private static readonly List<RemnantPaintedReflection> Active = new();
        private static readonly Matrix4x4[] WorldToStroke = new Matrix4x4[Capacity];
        private static readonly Vector4[] StrokeColor = new Vector4[Capacity];
        private static readonly int MatrixId = Shader.PropertyToID("_RemnantAccentWorldToLocal");
        private static readonly int ColorsId = Shader.PropertyToID("_RemnantAccentTint");
        private static readonly int CountId = Shader.PropertyToID("_RemnantReflectionCount");

        public Vector3 size = new(3f, .4f, .6f);
        [ColorUsage(false, true)] public Color color = Color.white;
        [Min(0f)] public float strength = .35f;
        [Range(0f, 1f)] public float facing = .5f;

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        internal static void Apply(Camera camera, bool enabled)
        {
            int count = 0;
            if (enabled)
            {
                var scene = SceneManager.GetActiveScene();
                foreach (var stroke in Active)
                {
                    if (stroke == null || !stroke.isActiveAndEnabled || stroke.strength <= 0f) continue;
                    if (stroke.gameObject.scene != camera.gameObject.scene && stroke.gameObject.scene != scene) continue;
                    Vector3 size = Vector3.Max(stroke.size, Vector3.one * .01f);
                    WorldToStroke[count] = Matrix4x4.Scale(new Vector3(2f / size.x, 2f / size.y, 2f / size.z)) *
                        stroke.transform.worldToLocalMatrix;
                    Color tint = stroke.color.linear * stroke.strength;
                    StrokeColor[count] = new Vector4(tint.r, tint.g, tint.b, stroke.facing);
                    if (++count == Capacity) break;
                }
            }

            Shader.SetGlobalInt(CountId, count);
            if (count == 0) return;
            Shader.SetGlobalMatrixArray(MatrixId, WorldToStroke);
            Shader.SetGlobalVectorArray(ColorsId, StrokeColor);
        }

        private void OnDrawGizmosSelected()
        {
            Matrix4x4 parent = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = color;
            Gizmos.DrawWireCube(Vector3.zero, size);
            Gizmos.matrix = parent;
        }
    }
}
