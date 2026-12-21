using System;
using System.Collections.Generic;
using _Project.Develop.Runtime.UI.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace _Project.Develop.Runtime.UI.Gameplay.Phone
{
    public class PhoneView : MonoBehaviour, IView
    {
        public event Action SettingsClicked;
        public event Action MapClicked;
        public event Action QuestsClicked;
        public event Action MessageClicked;

        [SerializeField] private Button settingsButton;
        [SerializeField] private Button mapButton;
        [SerializeField] private Button questsButton;
        [SerializeField] private Button messageButton;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject mapPanel;
        [SerializeField] private GameObject questsPanel;
        [SerializeField] private GameObject messagePanel;
        [SerializeField] private SettingsPanelView settingsPanelView;
        [SerializeField] private MapPanelView mapPanelView;
        [SerializeField] private QuestsPanelView questsPanelView;

        private static readonly Color ScreenInk = new(.025f, .058f, .047f);
        private static readonly Color PanelInk = new(.041f, .095f, .077f);
        private static readonly Color Trace = new(.22f, .44f, .34f);
        private static readonly Color Signal = new(.62f, .96f, .74f);
        private RectTransform _worldMenu;
        private CanvasGroup _displayGroup;
        private readonly List<MountedRect> _mounts = new();
        private readonly List<(GameObject item, bool active)> _hidden = new();
        private readonly List<(PhoneTab tab, Image marker)> _indicators = new();
        private RectTransform _home;
        private RectTransform _settingsCard;
        private PhoneTab _currentTab;
        private TMP_Text _pageTitle;
        private ScrollRect _questScroll;

        private sealed class MountedRect
        {
            public readonly RectTransform Item;
            public readonly Transform Parent;
            public readonly int Index;
            private readonly Vector2 _min, _max, _pivot, _size;
            private readonly Vector3 _position, _scale;
            private readonly Quaternion _rotation;

            public MountedRect(RectTransform item)
            {
                Item = item;
                Parent = item.parent;
                Index = item.GetSiblingIndex();
                _min = item.anchorMin;
                _max = item.anchorMax;
                _pivot = item.pivot;
                _size = item.sizeDelta;
                _position = item.anchoredPosition3D;
                _scale = item.localScale;
                _rotation = item.localRotation;
            }

            public void Restore()
            {
                Item.SetParent(Parent, false);
                Item.anchorMin = _min;
                Item.anchorMax = _max;
                Item.pivot = _pivot;
                Item.sizeDelta = _size;
                Item.anchoredPosition3D = _position;
                Item.localScale = _scale;
                Item.localRotation = _rotation;
            }
        }

        public void MountMenu(RectTransform display)
        {
            UnmountMenu();
            if (display == null || mapButton == null) return;

            var source = mapButton.transform.parent;
            var background = source.Find("MainVerticalBackground") as RectTransform;
            var buttons = new[] { mapButton, questsButton, settingsButton, messageButton };
            bool landscape = display.rect.width > display.rect.height;
            Vector2 size = landscape || background == null ? display.rect.size : background.rect.size;

            _worldMenu = MakeRect(display, landscape ? "Tablet UI" : "Phone menu", size, Vector2.zero);
            _displayGroup = _worldMenu.gameObject.AddComponent<CanvasGroup>();

            if (landscape)
                MountLandscape(background, buttons, size);
            else
            {
                // Original small-format/portrait layout, including the overlay panels.
                var originals = new List<RectTransform>();
                for (int i = 0; i < source.childCount; i++)
                {
                    if (source.GetChild(i) is not RectTransform item) continue;
                    if (item == background || Array.Exists(buttons, b => b != null && item == b.transform))
                        originals.Add(item);
                }

                foreach (var item in originals) Remember(item);
                foreach (var item in originals) item.SetParent(_worldMenu, false);
            }

            UpdateLandscape(_currentTab, false);
            SetDisplayInteractive(false);
        }

        private void MountLandscape(RectTransform background, Button[] buttons, Vector2 size)
        {
            foreach (var panel in new[] { mapPanel, questsPanel, settingsPanel, messagePanel })
                if (panel != null) Remember((RectTransform)panel.transform);
            if (background != null) Remember(background);

            var font = mapButton.GetComponentInChildren<TMP_Text>(true);
            Draw(_worldMenu, "Matte fill", size, Vector2.zero, ScreenInk);
            float left = Mathf.Min(270f, size.x * .27f);
            float margin = 14f;
            float width = size.x - left - 3f * margin;
            float height = size.y - 100f;
            var railCenter = new Vector2(-size.x * .5f + margin + left * .5f, -23f);
            var bodyCenter = new Vector2(size.x * .5f - margin - width * .5f, -23f);
            var bodySize = new Vector2(width, height);

            Draw(_worldMenu, "Header", new Vector2(size.x, 62f),
                new Vector2(0f, size.y * .5f - 31f), PanelInk);
            Draw(_worldMenu, "Header rule", new Vector2(size.x - 28f, 2f),
                new Vector2(0f, size.y * .5f - 63f), Trace);
            AddLabel(_worldMenu, font, "REMNANT  /  R404", 23f, Signal,
                new Vector2(left, 37f), new Vector2(railCenter.x, size.y * .5f - 31f));
            _pageTitle = AddLabel(_worldMenu, font, "ПЛАНШЕТ", 28f, Signal,
                new Vector2(width - 20f, 40f), new Vector2(bodyCenter.x, size.y * .5f - 31f));
            AddLabel(_worldMenu, font, "03:44   ·   41%", 18f, Signal, new Vector2(185f, 35f),
                new Vector2(size.x * .5f - 104f, size.y * .5f - 31f), TextAlignmentOptions.Right);

            RectTransform rail = MakeRect(_worldMenu, "Navigation", new Vector2(left, height), railCenter);
            Draw(rail, "Rail fill", rail.sizeDelta, Vector2.zero, PanelInk);
            Draw(rail, "Rail edge", new Vector2(2f, height), new Vector2(left * .5f - 1f, 0f), Trace);
            AddLabel(rail, font, "РАЗДЕЛЫ", 18f, Signal, new Vector2(left - 30f, 32f),
                new Vector2(0f, height * .5f - 25f));

            var tabs = new[] { PhoneTab.Map, PhoneTab.Quests, PhoneTab.Settings, PhoneTab.Message };
            var snapshots = new List<(RectTransform rect, PhoneTab tab)>();
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null) continue;
                var rect = (RectTransform)buttons[i].transform;
                Remember(rect);
                snapshots.Add((rect, tabs[i]));
            }

            float buttonScale = Mathf.Min(1f, (left - 34f) / 310f);
            float top = height * .5f - 80f;
            float row = Mathf.Min(78f, (height - 110f) / Mathf.Max(1, snapshots.Count));
            for (int i = 0; i < snapshots.Count; i++)
            {
                var (rect, tab) = snapshots[i];
                float y = top - i * row;
                rect.SetParent(rail, false);
                Center(rect, new Vector2(310f, 78f), new Vector2(6f, y), buttonScale);
                var marker = Draw(rail, "Active tab accent", new Vector2(3f, 45f * buttonScale),
                    new Vector2(-left * .5f + 9f, y), Signal);
                marker.gameObject.SetActive(false);
                _indicators.Add((tab, marker));
            }

            RectTransform body = MakeRect(_worldMenu, "Display area", bodySize, bodyCenter);
            Draw(body, "Content fill", bodySize, Vector2.zero, PanelInk);
            Draw(body, "Content rule", new Vector2(width, 2f), new Vector2(0f, -height * .5f + 1f), Trace);
            _home = MakeRect(body, "Home", bodySize, Vector2.zero);
            var wallpaper = MakeViewport(_home, "Wallpaper crop", bodySize - new Vector2(16f, 16f));
            if (background != null)
            {
                Remember(background);
                float aspect = background.GetComponent<Image>()?.sprite is Sprite sprite
                    ? sprite.rect.width / sprite.rect.height : background.rect.width / background.rect.height;
                float w = Mathf.Max(wallpaper.rect.width, wallpaper.rect.height * aspect);
                float h = w / aspect;
                background.SetParent(wallpaper, false);
                // Enlarge uniformly and crop to the forest, excluding the clock baked into the portrait texture.
                Center(background, new Vector2(w, h), new Vector2(0f, -.018f * h));
            }
            Draw(_home, "Wallpaper caption band", new Vector2(width - 16f, 50f),
                new Vector2(0f, -height * .5f + 33f), new Color(.025f, .058f, .047f, .90f));
            AddLabel(_home, font, "ВЫБЕРИ РАЗДЕЛ", 20f, Signal, new Vector2(width - 58f, 40f),
                new Vector2(0f, -height * .5f + 33f));

            LayoutMap(body, bodySize);
            LayoutQuests(body, bodySize);
            LayoutSettings(body, bodySize, font);
            if (messagePanel != null)
            {
                var rect = (RectTransform)messagePanel.transform;
                Remember(rect);
                Vector2 original = rect.rect.size;
                rect.SetParent(body, false);
                Center(rect, original, Vector2.zero, Fit(original, bodySize - new Vector2(32f, 32f)));
            }
        }

        private void LayoutMap(RectTransform body, Vector2 size)
        {
            if (mapPanel == null) return;
            var map = (RectTransform)mapPanel.transform;
            Remember(map);
            Vector2 nativeSize = map.rect.size;
            foreach (var name in new[] { "SettingsButton (1)", "QuestsButton (1)", "MapButton (1)" })
                HideWhileMounted(map.Find(name));

            // Only crop the actual map artwork, not the mission/hub targets: both stay in their original coordinates.
            Vector2 artwork = new(420f, 232f);
            float scale = Fit(artwork, size - new Vector2(22f, 22f));
            var viewport = MakeViewport(body, "Map viewport", artwork * scale);
            map.SetParent(viewport, false);
            Center(map, nativeSize, new Vector2(-56f, 21f) * scale, scale);
        }

        private void LayoutQuests(RectTransform body, Vector2 size)
        {
            if (questsPanel == null) return;
            var quests = (RectTransform)questsPanel.transform;
            Remember(quests);

            quests.SetParent(body, false);
            Center(quests, size - new Vector2(26f, 24f), Vector2.zero);
            foreach (var name in new[] { "Background", "SettingsButton", "QuestsButton", "MapButton" })
                HideWhileMounted(quests.Find(name));
            var entries = new[] { "MissionTitle", "EmptyState", "ActivePrimaryRoot", "OptionalsRoot", "CompletedPrimariesRoot" };
            var items = new List<RectTransform>();
            foreach (var name in entries)
            {
                if (quests.Find(name) is not RectTransform item) continue;
                Remember(item);
                items.Add(item);
            }

            var scrollRoot = MakeRect(quests, "Quest page", quests.rect.size, Vector2.zero);
            var viewport = MakeViewport(scrollRoot, "Quest scroll viewport", scrollRoot.rect.size);
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;
            _questScroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
            _questScroll.horizontal = false;
            _questScroll.movementType = ScrollRect.MovementType.Clamped;
            _questScroll.scrollSensitivity = 34f;
            _questScroll.viewport = viewport;

            // The wrappers are generated, but all labels and tracked objective instances are still the original objects.
            var stack = MakeRect(viewport, "Objectives layout", Vector2.zero, Vector2.zero);
            stack.anchorMin = new Vector2(0f, 1f);
            stack.anchorMax = new Vector2(1f, 1f);
            stack.pivot = new Vector2(.5f, 1f);
            stack.anchoredPosition3D = Vector3.zero;
            var layout = stack.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = 12f;
            layout.padding = new RectOffset(14, 14, 12, 12);
            var fitter = stack.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            foreach (var item in items)
                item.SetParent(stack, false);
            _questScroll.content = stack;
        }

        private void LayoutSettings(RectTransform body, Vector2 size, TMP_Text font)
        {
            if (settingsPanel == null) return;
            var rect = (RectTransform)settingsPanel.transform;
            Remember(rect);
            Vector2 original = rect.rect.size;
            var tray = _settingsCard = MakeRect(body, "Settings card",
                new Vector2(Mathf.Min(490f, size.x - 40f), size.y - 45f), Vector2.zero);
            Draw(tray, "Settings tint", tray.rect.size, Vector2.zero, ScreenInk);
            AddLabel(tray, font, "ЗВУК И УПРАВЛЕНИЕ", 22f, Signal,
                new Vector2(tray.rect.width - 30f, 40f), new Vector2(0f, tray.rect.height * .5f - 28f));
            rect.SetParent(tray, false);
            float scale = Fit(new Vector2(296f, 340f), tray.rect.size - new Vector2(24f, 63f));
            Center(rect, original, new Vector2(0f, -15f), scale);
            foreach (var name in new[] { "VolumeSlider", "SensitivitySlider" })
            {
                if (rect.Find(name) is not RectTransform slider) continue;
                Remember(slider);
                slider.sizeDelta = new Vector2(293f, slider.sizeDelta.y);
            }
        }

        private void Remember(RectTransform rect)
        {
            if (!_mounts.Exists(m => m.Item == rect)) _mounts.Add(new MountedRect(rect));
        }

        private void HideWhileMounted(Transform item)
        {
            if (item == null) return;
            _hidden.Add((item.gameObject, item.gameObject.activeSelf));
            item.gameObject.SetActive(false);
        }

        private static float Fit(Vector2 native, Vector2 available) =>
            Mathf.Min(available.x / Mathf.Max(1f, native.x), available.y / Mathf.Max(1f, native.y));

        private RectTransform MakeRect(RectTransform parent, string label, Vector2 size, Vector2 position)
        {
            var go = new GameObject(label, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            Center(rect, size, position);
            return rect;
        }

        private RectTransform MakeViewport(RectTransform parent, string label, Vector2 size)
        {
            var rect = MakeRect(parent, label, size, Vector2.zero);
            rect.gameObject.AddComponent<RectMask2D>();
            return rect;
        }

        private Image Draw(RectTransform parent, string label, Vector2 size, Vector2 pos, Color color)
        {
            var graphic = MakeRect(parent, label, size, pos).gameObject.AddComponent<Image>();
            graphic.color = color;
            graphic.raycastTarget = false;
            return graphic;
        }

        private TMP_Text AddLabel(RectTransform parent, TMP_Text template, string value, float fontSize,
            Color color, Vector2 size, Vector2 pos, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var label = MakeRect(parent, value, size, pos).gameObject.AddComponent<TextMeshProUGUI>();
            if (template != null)
                label.font = template.font;
            label.text = value;
            label.fontSize = fontSize;
            label.color = color;
            label.enableWordWrapping = false;
            label.raycastTarget = false;
            label.alignment = align;
            return label;
        }

        private static void Center(RectTransform rect, Vector2 size, Vector2 position, float scale = 1f)
        {
            Vector2 center = new(.5f, .5f);
            rect.anchorMin = rect.anchorMax = rect.pivot = center;
            rect.sizeDelta = size;
            rect.anchoredPosition3D = position;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one * scale;
        }

        public void SetDisplayInteractive(bool enabled)
        {
            if (_displayGroup == null) return;
            _displayGroup.interactable = enabled;
            _displayGroup.blocksRaycasts = enabled;
        }

        public void UnmountMenu()
        {
            if (_worldMenu == null) return;
            // Restore parent first, then the original sibling order (which can include unmounted siblings).
            foreach (var mount in _mounts)
                if (mount.Item != null && mount.Parent != null) mount.Restore();
            _mounts.Sort((a, b) => a.Index.CompareTo(b.Index));
            foreach (var mount in _mounts)
                if (mount.Item != null && mount.Parent != null) mount.Item.SetSiblingIndex(mount.Index);
            foreach (var (item, active) in _hidden)
                if (item != null) item.SetActive(active);
            DestroyLayout(_worldMenu.gameObject);
            _mounts.Clear();
            _hidden.Clear();
            _indicators.Clear();
            _worldMenu = null;
            _displayGroup = null;
            _home = null;
            _settingsCard = null;
            _pageTitle = null;
            _questScroll = null;
        }

        private void UpdateLandscape(PhoneTab tab, bool changed)
        {
            if (_home == null) return;
            _home.gameObject.SetActive(tab == PhoneTab.None);
            if (_settingsCard != null) _settingsCard.gameObject.SetActive(tab == PhoneTab.Settings);
            foreach (var (key, marker) in _indicators)
                marker.gameObject.SetActive(tab == key);
            _pageTitle.text = tab switch
            {
                PhoneTab.Map => "КАРТА",
                PhoneTab.Quests => "ЗАДАНИЯ",
                PhoneTab.Settings => "НАСТРОЙКИ",
                PhoneTab.Message => "СООБЩЕНИЯ",
                _ => "ПЛАНШЕТ"
            };
            if (changed && tab == PhoneTab.Quests && _questScroll != null)
            {
                Canvas.ForceUpdateCanvases();
                _questScroll.verticalNormalizedPosition = 1f;
            }
        }

        private static void DestroyLayout(UnityEngine.Object target)
        {
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        [SerializeField] private PhoneModelView modelPrefab;
        public PhoneModelView ModelPrefab => modelPrefab;

        public bool IsVisible => gameObject.activeSelf;
        public SettingsPanelView SettingsPanelView => settingsPanelView;
        public MapPanelView MapPanelView => mapPanelView;
        public QuestsPanelView QuestsPanelView => questsPanelView;

        private void OnEnable()
        {
            if (settingsButton != null)
                settingsButton.onClick.AddListener(OnSettingsClicked);

            if (mapButton != null)
                mapButton.onClick.AddListener(OnMapClicked);

            if (questsButton != null)
                questsButton.onClick.AddListener(OnQuestsClicked);

            if (messageButton != null)
                messageButton.onClick.AddListener(OnMessageClicked);
        }

        private void OnDisable()
        {
            if (settingsButton != null)
                settingsButton.onClick.RemoveListener(OnSettingsClicked);

            if (mapButton != null)
                mapButton.onClick.RemoveListener(OnMapClicked);

            if (questsButton != null)
                questsButton.onClick.RemoveListener(OnQuestsClicked);

            if (messageButton != null)
                messageButton.onClick.RemoveListener(OnMessageClicked);
        }

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
        }

        public void ShowTab(PhoneTab tab)
        {
            SetPanelActive(settingsPanel, tab == PhoneTab.Settings);
            SetPanelActive(mapPanel, tab == PhoneTab.Map);
            SetPanelActive(questsPanel, tab == PhoneTab.Quests);
            SetPanelActive(messagePanel, tab == PhoneTab.Message);
            bool changed = _currentTab != tab;
            _currentTab = tab;
            UpdateLandscape(tab, changed);
            SelectTabButton(tab);
        }

        private void SelectTabButton(PhoneTab tab)
        {
            Button button = tab switch
            {
                PhoneTab.Settings => settingsButton,
                PhoneTab.Map => mapButton,
                PhoneTab.Quests => questsButton,
                PhoneTab.Message => messageButton,
                _ => null
            };

            if (EventSystem.current == null)
                return;

            EventSystem.current.SetSelectedGameObject(button != null ? button.gameObject : null);
        }

        private static void SetPanelActive(GameObject panel, bool active)
        {
            if (panel != null)
                panel.SetActive(active);
        }

        private void OnSettingsClicked() => SettingsClicked?.Invoke();

        private void OnMapClicked() => MapClicked?.Invoke();

        private void OnQuestsClicked() => QuestsClicked?.Invoke();

        private void OnMessageClicked() => MessageClicked?.Invoke();
    }
}
