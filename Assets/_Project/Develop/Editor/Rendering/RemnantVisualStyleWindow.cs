using System.Linq;
using _Project.Develop.Runtime.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace _Project.Develop.Editor.Rendering
{
    public sealed class RemnantVisualStyleWindow : EditorWindow
    {
        private const string RendererPath = "Assets/_Project/Art/Rendering/RemnantRenderer.asset";
        [MenuItem("Tools/REMNANT/Visual Style")]
        public static void Open() => GetWindow<RemnantVisualStyleWindow>("REMNANT Visual Style");

        private void OnGUI()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            var feature = renderer == null ? null : renderer.rendererFeatures.OfType<RemnantGraphicStyleFeature>().FirstOrDefault();
            if (feature == null)
            {
                EditorGUILayout.HelpBox("REMNANT style renderer feature is not installed.", MessageType.Info);
                return;
            }
            EditorGUILayout.LabelField("Основной стиль", EditorStyles.boldLabel);
            bool active = EditorGUILayout.Toggle("Включён", feature.isActive);
            if (active != feature.isActive)
            {
                Undo.RecordObject(feature, "Toggle REMNANT style");
                feature.SetActive(active);
                RemnantGraphicMaterialUtility.Apply(active);
                Shader.SetGlobalVector("_RemnantGraphicSurface", active ? new Vector4(feature.settings.materialStyle,feature.settings.textureDetail,feature.settings.normalDetail,0.025f) : Vector4.zero);
                renderer.SetDirty();
                EditorUtility.SetDirty(feature);
                var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(
                    "Assets/_Project/Art/Rendering/GraphicStyle/Remnant_IndustrialColor.asset");
                foreach (var volume in Object.FindObjectsOfType<UnityEngine.Rendering.Volume>(true))
                {
                    if (volume.sharedProfile != profile) continue;
                    Undo.RecordObject(volume, "Toggle REMNANT color profile");
                    volume.enabled = active;
                    if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(volume.gameObject.scene);
                }
            }
            var serialized = new SerializedObject(feature);
            serialized.Update();
            var settings = serialized.FindProperty("settings");
            Draw(settings, "materialStyle", "Графичные материалы");
            Draw(settings, "textureDetail", "Детализация текстур");
            Draw(settings, "normalDetail", "Детализация рельефа");
            Draw(settings, "shadowThreshold", "Порог тени");
            Draw(settings, "keyThreshold", "Порог яркого света");
            Draw(settings, "strength", "Сила обработки кадра");
            Draw(settings, "tonalBands", "Тональные переходы");
            Draw(settings, "bandCount", "Количество градаций");
            Draw(settings, "outlineStrength", "Сила контуров");
            Draw(settings, "outlinePixels", "Толщина контуров");
            Draw(settings, "outlineFadeDistance", "Дальность контуров");
            Draw(settings, "showInSceneView", "Показывать в Scene");
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Живая тьма", EditorStyles.boldLabel);
            Draw(settings, "livingShadows", "Локальные зоны включены");
            if (serialized.ApplyModifiedProperties())
            {
                renderer.SetDirty();
                SceneView.RepaintAll();
            }
            EditorGUILayout.HelpBox("Тьма работает только внутри объектов Living Shadow Zone и только на тёмных участках. Выдели зону, чтобы изменить размер и движение.", MessageType.None);
            if (GUILayout.Button("Добавить зону в центр Scene View"))
            {
                var go = new GameObject("Living Shadow Zone");
                Undo.RegisterCreatedObjectUndo(go, "Create living shadow zone");
                go.transform.position = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
                go.AddComponent<RemnantShadowZone>();
                Selection.activeGameObject = go;
                EditorSceneManager.MarkSceneDirty(go.scene);
            }
            if (GUILayout.Button("Выделить профиль цвета"))
                Selection.activeObject = AssetDatabase.LoadMainAssetAtPath("Assets/_Project/Art/Rendering/GraphicStyle/Remnant_IndustrialColor.asset");
        }
        private static void Draw(SerializedProperty settings, string field, string label) =>
            EditorGUILayout.PropertyField(settings.FindPropertyRelative(field), new GUIContent(label));
    }
}
