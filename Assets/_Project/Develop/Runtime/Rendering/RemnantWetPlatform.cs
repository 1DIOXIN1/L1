using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace _Project.Develop.Runtime.Rendering
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class RemnantWetPlatform : MonoBehaviour
    {
        private static readonly List<RemnantWetPlatform> Active = new();
        private static readonly int BoundsId = Shader.PropertyToID("_RemnantWetBounds");
        private static readonly int SurfaceId = Shader.PropertyToID("_RemnantWetSurface");

        [Serializable]
        public struct Pool
        {
            public Vector2 offset;
            public Vector2 radius;
        }

        private static readonly int PoolsId = Shader.PropertyToID("_RemnantWetPools");
        private static readonly Vector4[] Pools = new Vector4[2];

        public Pool firstPool;
        public Pool secondPool;
        public Vector2 size = new(18f, 9f);
        [Range(0f, 1f)] public float strength = .8f;

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        internal static void Apply(Material material)
        {
            foreach (var platform in Active)
            {
                if (platform == null || !platform.isActiveAndEnabled || platform.strength <= 0 ||
                    platform.gameObject.scene != SceneManager.GetActiveScene()) continue;

                var p = platform.transform.position;
                material.SetVector(BoundsId, new Vector4(p.x, p.z, Mathf.Max(.1f, platform.size.x * .5f),
                    Mathf.Max(.1f, platform.size.y * .5f)));
                material.SetVector(SurfaceId, new Vector4(p.y, platform.strength, 0, 0));
                Pools[0] = PackPool(platform.firstPool);
                Pools[1] = PackPool(platform.secondPool);
                material.SetVectorArray(PoolsId, Pools);
                return;
            }

            material.SetVector(SurfaceId, Vector4.zero);
        }

        private static Vector4 PackPool(Pool pool)
        {
            if (pool.radius.x <= 0f || pool.radius.y <= 0f) return Vector4.zero;
            return new Vector4(pool.offset.x, pool.offset.y, 1f / pool.radius.x, 1f / pool.radius.y);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(transform.position, new Vector3(size.x, .06f, size.y));
        }
    }
}
