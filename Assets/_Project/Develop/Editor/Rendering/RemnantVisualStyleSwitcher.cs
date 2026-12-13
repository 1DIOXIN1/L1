using System.Linq;
using _Project.Develop.Runtime.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace _Project.Develop.Editor.Rendering
{
    public static class RemnantVisualStyleSwitcher
    {
        public const string GraphicPath="Assets/_Project/Art/Rendering/GraphicStyle/Graphic_Preset.asset";
        public const string PainterlyPath="Assets/_Project/Art/Rendering/PainterlyStyle/Painterly_Preset.asset";
        public static UniversalRendererData Renderer => AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/_Project/Art/Rendering/RemnantRenderer.asset");
        public static RemnantGraphicStyleFeature Feature => Renderer.rendererFeatures.OfType<RemnantGraphicStyleFeature>().FirstOrDefault();
        public static RemnantVisualStylePreset Preset(bool painterly) => AssetDatabase.LoadAssetAtPath<RemnantVisualStylePreset>(painterly?PainterlyPath:GraphicPath);
        public static RemnantVisualStylePreset ActivePreset => FindPreset(Selected);
        public static int Selected => !Feature.isActive ? 0 : Feature.settings.forgeSurface != null ? 3 : Feature.settings.painterly ? 2 : 1;

        private static RemnantVisualStylePreset FindPreset(int selection) => selection switch
        {
            1 => Preset(false),
            2 => Preset(true),
            3 => AssetDatabase.LoadAssetAtPath<RemnantVisualStylePreset>("Assets/_Project/Art/Rendering/Forge/Forge_Preset.asset"),
            _ => null
        };
        public static void SaveCurrent()
        {
            var f=Feature;
            if(!f.isActive)return;
            var preset=ActivePreset;
            if(preset==null)return;
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(f.settings),preset.settings);
            EditorUtility.SetDirty(preset);
        }
        public static void Apply(int selection)
        {
            var f=Feature;var r=Renderer;
            if(f==null)return;
            var preset=FindPreset(selection);
            if(selection!=0 && preset==null)return;
            SaveCurrent();
            Undo.RecordObject(f,"Switch REMNANT visual style");
            if(preset!=null)JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(preset.settings),f.settings);
            f.SetActive(selection!=0);
            RemnantGraphicMaterialUtility.Apply(selection!=0,preset!=null?preset.surfaceShader:null);
            Shader.SetGlobalVector("_RemnantGraphicSurface",selection==0?Vector4.zero:new Vector4(f.settings.materialStyle,f.settings.textureDetail,f.settings.normalDetail,.025f));
            foreach(var volume in Object.FindObjectsOfType<Volume>(true))
            {
                if(volume.name!="REMNANT Visual Style" || !volume.gameObject.scene.IsValid())continue;
                Undo.RecordObject(volume,"Switch REMNANT color profile");
                volume.enabled=selection!=0;
                if(preset!=null)volume.sharedProfile=preset.colorProfile;
                PrefabUtility.RecordPrefabInstancePropertyModifications(volume);
                EditorSceneManager.MarkSceneDirty(volume.gameObject.scene);
            }
            foreach(var transform in Object.FindObjectsOfType<Transform>(true))
            {
                if(transform.name!="Painterly Lighting" || !transform.gameObject.scene.IsValid())continue;
                Undo.RecordObject(transform.gameObject,"Switch painterly lights");
                transform.gameObject.SetActive(selection==2);
                EditorSceneManager.MarkSceneDirty(transform.gameObject.scene);
            }
            f.Create();r.SetDirty();EditorUtility.SetDirty(f);EditorUtility.SetDirty(r);
            SceneView.RepaintAll();
        }
    }
}
