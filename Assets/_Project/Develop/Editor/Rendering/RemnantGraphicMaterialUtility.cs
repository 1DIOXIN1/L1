using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace _Project.Develop.Editor.Rendering
{
    public static class RemnantGraphicMaterialUtility
    {
        private const string PainterlyTextures = "Assets/_Project/Art/Textures/PainterlyStyle/";
        private const string PaintedAlbedoKeyword = "_REMNANT_PAINTED_ALBEDO";
        private const string PaintedMasonryKeyword = "_REMNANT_PAINTED_MASONRY";
        private static readonly Dictionary<string, string> PaintedSurfaces = new()
        {
            { "c9fa2d4f975e0cf4ebfe601093db1d0c", "Platform_Painted" },
            { "a0f1ca8aaf3855c488f8bdfe08222f1e", "Wall_Painted" },
            { "e7a6cf07bb5172541a477ed9f70cc0b1", "Vault_Painted" },
            { "44176ea9352c00f4b84a39a2a6f11db5", "Carriage_Painted" },
            { "d2b1f9d087292554ea274f7838ba3255", "Carriage_Ivory" },
            { "494f1fdd2652f6743a271f8ad92cc4fe", "Carriage_Glass" },
            { "64cb516627ff45f46b59c920957c5fbb", "Arch_Stone" },
            { "18b86e3b18e47a9418e1bd454f866a1e", "Glazed_Dado" },
            { "698968491f66ea347805285e6cb3ed03", "Crate_Pine" },
            { "f5a6070916a22b44cbcdff0915fbe72c", "Canvas_Ochre" },
            { "184ead3b03d0a2b428ecab3bd31c652f", "Canvas_Slate" },
            { "e453ab3f3e168954dabcdfdfc08b3796", "Industrial_Painted_Metal" }
        };

        public static void Apply(bool enabled, Shader surfaceShader = null)
        {
            var variants = new Dictionary<Material, Material>();
            bool painterly = enabled && surfaceShader != null && surfaceShader.FindPropertyIndex("_RemnantBrushMap") >= 0;
            var brush = painterly ? AssetDatabase.LoadAssetAtPath<Texture2D>(PainterlyTextures + "DryBrush_Pigment.png") : null;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] {"Assets/_Project/Art/Materials/GraphicStyle"}))
            {
                var graphic = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (enabled && surfaceShader != null && graphic.shader != surfaceShader)
                {
                    Undo.RecordObject(graphic, "Switch REMNANT surface shader");
                    graphic.shader = surfaceShader;
                    EditorUtility.SetDirty(graphic);
                }
                string sourceGuid = graphic.GetTag("RemnantOriginalMaterial", false, "");
                if (painterly)
                {
                    if (graphic.GetTexture("_RemnantBrushMap") != brush)
                    {
                        Undo.RecordObject(graphic, "Assign painterly brush map");
                        graphic.SetTexture("_RemnantBrushMap", brush);
                        EditorUtility.SetDirty(graphic);
                    }
                    ApplyPaintedSurface(graphic, sourceGuid);
                }
                var source = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(sourceGuid));
                if (source != null) variants[enabled ? source : graphic] = enabled ? graphic : source;
            }
            foreach (var renderer in Object.FindObjectsOfType<MeshRenderer>(true))
            {
                if (!renderer.gameObject.scene.IsValid()) continue;
                var materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material replacement;
                    if (materials[i] != null && variants.TryGetValue(materials[i], out replacement))
                    { materials[i] = replacement; changed = true; }
                }
                if (!changed) continue;
                Undo.RecordObject(renderer, "Toggle graphic materials");
                renderer.sharedMaterials = materials;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                if (!Application.isPlaying)
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(renderer.gameObject.scene);
            }
            foreach (var light in Object.FindObjectsOfType<Light>(true))
            {
                if (light.name != "Graphic Key - Platform") continue;
                Undo.RecordObject(light, "Toggle graphic key light");
                light.enabled = enabled && !painterly;
            }
        }

        private static void ApplyPaintedSurface(Material material, string sourceGuid)
        {
            const string property = "_RemnantPaintedAlbedo";
            if (!material.HasProperty(property)) return;
            string file = null;
            PaintedSurfaces.TryGetValue(sourceGuid, out file);
            var texture = file == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(PainterlyTextures + file + ".png");
            bool masonry = texture != null && file == "Arch_Stone";
            bool albedo = texture != null && !masonry;
            if (material.GetTexture(property) == texture &&
                material.IsKeywordEnabled(PaintedAlbedoKeyword) == albedo &&
                material.IsKeywordEnabled(PaintedMasonryKeyword) == masonry) return;
            Undo.RecordObject(material, "Assign illustrated surface");
            material.SetTexture(property, texture);
            material.SetKeyword(new UnityEngine.Rendering.LocalKeyword(material.shader, PaintedAlbedoKeyword), albedo);
            material.SetKeyword(new UnityEngine.Rendering.LocalKeyword(material.shader, PaintedMasonryKeyword), masonry);
            EditorUtility.SetDirty(material);
        }
    }
}
