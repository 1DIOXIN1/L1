using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters.Presentation
{
    public sealed class EnemyDeathFade : IDisposable
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColor = Shader.PropertyToID("_Color");

        private readonly List<(Material Material, int ColorProperty, Color OriginalColor)> _materials = new();
        private readonly float _duration;
        private float _elapsed;

        public EnemyDeathFade(Renderer[] renderers, float duration)
        {
            _duration = Mathf.Max(0.01f, duration);
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null || renderer is ParticleSystemRenderer)
                    continue;

                Material[] slots = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    Material original = slots[i];
                    if (original == null || !original.HasProperty("_SrcBlend") || !original.HasProperty("_DstBlend"))
                        continue;

                    bool usesUrpSurface = original.HasProperty("_Surface");
                    int colorProperty = usesUrpSurface && original.HasProperty(BaseColor) ? BaseColor : LegacyColor;
                    if (!original.HasProperty(colorProperty))
                        continue;

                    Material instance = new(original);
                    ConfigureTransparent(instance, usesUrpSurface);
                    _materials.Add((instance, colorProperty, instance.GetColor(colorProperty)));
                    slots[i] = instance;
                    changed = true;
                }

                if (changed)
                    renderer.sharedMaterials = slots;
            }
        }

        public bool Tick(float deltaTime)
        {
            _elapsed += deltaTime;
            float opacity = 1f - Mathf.Clamp01(_elapsed / _duration);
            foreach (var entry in _materials)
            {
                Color color = entry.OriginalColor;
                color.a *= opacity;
                entry.Material.SetColor(entry.ColorProperty, color);
            }

            return _elapsed >= _duration;
        }

        public void Dispose()
        {
            foreach (var entry in _materials)
                UnityEngine.Object.Destroy(entry.Material);

            _materials.Clear();
        }

        private static void ConfigureTransparent(Material material, bool usesUrpSurface)
        {
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_ZWrite"))
                material.SetInt("_ZWrite", 0);

            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            if (usesUrpSurface)
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
                material.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.DisableKeyword("_ALPHAMODULATE_ON");
                material.SetShaderPassEnabled("DepthOnly", false);
                material.SetShaderPassEnabled("DepthNormals", false);
                material.SetShaderPassEnabled("ShadowCaster", false);
            }
            else
            {
                if (material.HasProperty("_Mode"))
                    material.SetFloat("_Mode", 2f);

                material.DisableKeyword("_ALPHATEST_ON");
                material.EnableKeyword("_ALPHABLEND_ON");
            }

            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
        }
    }
}
