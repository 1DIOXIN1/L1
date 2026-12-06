using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace _Project.Develop.Editor.Rendering
{
    public static class RemnantGraphicMaterialUtility
    {
        public static void Apply(bool enabled)
        {
            var variants = new Dictionary<Material, Material>();
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] {"Assets/_Project/Art/Materials/GraphicStyle"}))
            {
                var graphic = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                string sourceGuid = graphic.GetTag("RemnantOriginalMaterial", false, "");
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
                light.enabled = enabled;
            }
        }
    }
}
