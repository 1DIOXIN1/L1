using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace _Project.Develop.Runtime.Rendering
{
    [DefaultExecutionOrder(-500), DisallowMultipleComponent]
    public sealed class RemnantPainterlyActor : MonoBehaviour
    {
        [SerializeField] private RemnantGraphicStyleFeature style;
        [SerializeField] private Shader graphicShader;
        [SerializeField] private Shader painterlyShader;
        [SerializeField] private Texture2D brush;

        private static readonly int BrushMap = Shader.PropertyToID("_RemnantBrushMap");
        private static readonly int Surface = Shader.PropertyToID("_Surface");
        private static readonly Dictionary<(Material Source, Shader Shader), Variant> SharedVariants = new();
        private readonly Dictionary<(Material Source, Shader Shader), Variant> acquired = new();

        private sealed class Variant
        {
            public Material material;
            public int users;
        }

        private void Awake()
        {
            if (style == null || !style.isActive) return;
            Shader surfaceShader = style.settings.forgeSurface != null
                ? style.settings.forgeSurface
                : style.settings.painterly ? painterlyShader : graphicShader;
            if (surfaceShader == null) return;

            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is not MeshRenderer && renderer is not SkinnedMeshRenderer) continue;
                var slots = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    var original = slots[i];
                    if (original == null || original.shader == null ||
                        original.shader.name != "Universal Render Pipeline/Lit" ||
                        original.renderQueue >= (int)RenderQueue.Transparent || original.GetFloat(Surface) > .5f) continue;

                    slots[i] = GetVariant(original, surfaceShader);
                    changed = true;
                }

                if (changed) renderer.sharedMaterials = slots;
            }
        }

        private Material GetVariant(Material source, Shader surfaceShader)
        {
            var key = (source, surfaceShader);
            if (acquired.TryGetValue(key, out var existing)) return existing.material;
            if (!SharedVariants.TryGetValue(key, out var variant))
            {
                var painted = new Material(source)
                {
                    name = source.name + " (" + surfaceShader.name + ")",
                    hideFlags = HideFlags.DontSave,
                    shader = surfaceShader,
                    renderQueue = source.renderQueue
                };
                painted.shaderKeywords = source.shaderKeywords;
                if (painted.HasProperty(BrushMap)) painted.SetTexture(BrushMap, brush);
                variant = new Variant { material = painted };
                SharedVariants.Add(key, variant);
            }

            variant.users++;
            acquired.Add(key, variant);
            return variant.material;
        }

        private void OnDestroy()
        {
            foreach (var entry in acquired)
            {
                if (--entry.Value.users > 0) continue;
                SharedVariants.Remove(entry.Key);
                Destroy(entry.Value.material);
            }
            acquired.Clear();
        }
    }
}
