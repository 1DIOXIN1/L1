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
            EditorGUILayout.LabelField("Визуальный стиль", EditorStyles.boldLabel);
            EditorGUI.BeginDisabledGroup(Application.isPlaying);
            int selected = RemnantVisualStyleSwitcher.Selected;
            int next = EditorGUILayout.Popup("Пресет", selected - 1, new[]{"Graphic / Lightmatter", "Painterly / Arcane", "Forge 2.0 / Tactical"}) + 1;
            if(next!=selected)RemnantVisualStyleSwitcher.Apply(next);
            EditorGUI.EndDisabledGroup();
            if(feature.settings.painterly)
                EditorGUILayout.HelpBox("Живописные поверхности, цветные тени, мазки кисти и выборочные блики. Настройки этого пресета сохраняются отдельно от Graphic.", MessageType.None);
            var serialized = new SerializedObject(feature);
            serialized.Update();
            var settings = serialized.FindProperty("settings");
            if (feature.settings.forgeSurface != null)
            {
                Draw(settings, "forgeQuality", "Качество эффектов");
                Draw(settings, "strength", "Сила обработки кадра");
                Draw(settings, "exposure", "Экспозиция (EV)");
                if (settings.FindPropertyRelative("forgeQuality").enumValueIndex == (int)RemnantGraphicStyleFeature.StyleSettings.ForgeQuality.MaxFPS)
                    EditorGUILayout.HelpBox("Max FPS сохраняет PBR, запечённый свет, локальные отражения и FXAA. Полноэкранные эффекты Forge отключены.", MessageType.Info);
                else
                {
                    Draw(settings, "haze", "Дымка вдали");
                    Draw(settings, "localContrast", "Локальный контраст");

                    Draw(settings, "forgeTAA", "TAA в игре");
                    EditorGUILayout.HelpBox("Performance использует FXAA. Для TAA нужна одиночная камера без MSAA и динамического разрешения.", MessageType.None);
                    Draw(settings, "forgeWater", "Лужи в NewMetro");
                    Draw(settings, "forgeMotes", "Пыль в лучах");
                    Draw(settings, "forgeLens", "Блики объектива");
                    Draw(settings, "forgeMetal", "Шлифованный металл");
                    EditorGUILayout.LabelField("Эффекты • 0 выключает эффект", EditorStyles.miniLabel);
                    Draw(settings, "forgeShafts", "Лучи светильников");
                    Draw(settings, "forgeFog", "Объёмный туман");
                    Draw(settings, "forgeDepth", "Параллакс швов");
                    Draw(settings, "forgeEdge", "Износ кромок");
                    Draw(settings, "forgeAdapt", "Адаптация глаз (Game)");
                    Draw(settings, "forgeReflections", "Отражения SSR");
                    Draw(settings, "forgeWear", "Фактура материалов");
                    Draw(settings, "forgeCloseDetail", "Детали вблизи");
                    Draw(settings, "contactShade", "Контактные тени");
                    Draw(settings, "grainDetail", "Микрофактура");
                    Draw(settings, "grazingLight", "Блики под углом");
                    Draw(settings, "showInSceneView", "Показывать в Scene");
                }
                if (serialized.ApplyModifiedProperties())
                {
                    RemnantVisualStyleSwitcher.SaveCurrent();
                    renderer.SetDirty();
                    SceneView.RepaintAll();
                }
                return;
            }
            if(feature.settings.painterly)
            {
                Draw(settings,"brushStrength","Выраженность мазков");
                Draw(settings,"brushScale","Масштаб кисти");
                Draw(settings,"paintedHighlights","Живописные блики");
                Draw(settings,"painterlyShadowLift","Яркость теней");
                Draw(settings,"painterlyDesaturation","Приглушение цветов");
            }
            else Draw(settings, "materialStyle", "Графичные материалы");
            Draw(settings, "textureDetail", "Детализация текстур");
            if(!feature.settings.painterly)
            {
                Draw(settings, "normalDetail", "Детализация рельефа");
                Draw(settings, "shadowThreshold", "Порог тени");
                Draw(settings, "keyThreshold", "Порог яркого света");
            }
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
                RemnantVisualStyleSwitcher.SaveCurrent();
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
                Selection.activeObject = RemnantVisualStyleSwitcher.ActivePreset?.colorProfile;
        }
        private static void Draw(SerializedProperty settings, string field, string label) =>
            EditorGUILayout.PropertyField(settings.FindPropertyRelative(field), new GUIContent(label));
    }
}
