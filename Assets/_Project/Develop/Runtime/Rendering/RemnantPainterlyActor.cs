using System;
using System.Collections.Generic;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters;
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
        private static readonly int AlbedoColor = Shader.PropertyToID("_BaseColor");
        private static readonly int AlbedoMap = Shader.PropertyToID("_BaseMap");
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int EmissionMap = Shader.PropertyToID("_EmissionMap");
        private static readonly Dictionary<(Material Source, Shader Shader, bool RobotBody), Variant> SharedVariants = new();
        private readonly Dictionary<(Material Source, Shader Shader, bool RobotBody), Variant> acquired = new();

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

            bool forgeRobot = surfaceShader.name == "REMNANT/Forge Lit" && GetComponent<EnemyBase>() != null;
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

                    bool robotBody = forgeRobot && renderer is SkinnedMeshRenderer && IsRobotBodySurface(original);
                    slots[i] = GetVariant(original, surfaceShader, robotBody);
                    changed = true;
                }

                if (changed) renderer.sharedMaterials = slots;
            }
        }

        private Material GetVariant(Material source, Shader surfaceShader, bool robotBody)
        {
            var key = (source, surfaceShader, robotBody);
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
                if (robotBody) TuneRobotBody(source, painted);
                variant = new Variant { material = painted };
                SharedVariants.Add(key, variant);
            }

            variant.users++;
            acquired.Add(key, variant);
            return variant.material;
        }

        private static bool IsRobotBodySurface(Material source)
        {
            if (!source.HasProperty(AlbedoColor) || source.IsKeywordEnabled("_EMISSION")) return false;
            string n = source.name;
            return n.IndexOf("Optic", StringComparison.OrdinalIgnoreCase) < 0 &&
                   n.IndexOf("Stencil", StringComparison.OrdinalIgnoreCase) < 0 &&
                   n.IndexOf("HazardInk", StringComparison.OrdinalIgnoreCase) < 0 &&
                   !n.StartsWith("Chef_Canvas", StringComparison.Ordinal) &&
                   !n.StartsWith("Teacher_Shirt", StringComparison.Ordinal);
        }

        private static void TuneRobotBody(Material source, Material variant)
        {
            Color albedo = source.GetColor(AlbedoColor);
            float peak = Mathf.Max(albedo.r, Mathf.Max(albedo.g, albedo.b));
            float lift = Mathf.Lerp(1.30f, 1.64f, 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(peak / .22f)));
            variant.SetColor(AlbedoColor, new Color(albedo.r * lift, albedo.g * lift, albedo.b * lift, albedo.a));
            // Texture-coloured fill keeps the armour legible in deep shadow without lighting the scene.
            if (!variant.HasProperty(EmissionColor) || !variant.HasProperty(EmissionMap)) return;
            Texture albedoMap = source.GetTexture(AlbedoMap);
            variant.SetTexture(EmissionMap, albedoMap != null ? albedoMap : Texture2D.whiteTexture);
            float fill = .15f + .034f * (1f - Mathf.Clamp01(peak / .18f)) / Mathf.Max(peak, .015f);
            variant.SetColor(EmissionColor, new Color(albedo.r * fill, albedo.g * fill, albedo.b * fill, 1f));
            variant.EnableKeyword("_EMISSION");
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
