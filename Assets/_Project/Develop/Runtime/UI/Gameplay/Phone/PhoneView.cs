using System;
using _Project.Develop.Runtime.UI.Core;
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

        private RectTransform _worldMenu;
        private RectTransform _menuParent;
        private CanvasGroup _displayGroup;
        private RectTransform[] _menuItems;
        private int[] _menuSiblingIndices;

        public void MountMenu(RectTransform display)
        {
            _menuParent = (RectTransform)mapButton.transform.parent;
            var background = (RectTransform)_menuParent.Find("MainVerticalBackground");
            var items = new System.Collections.Generic.List<RectTransform>();
            for (int i = 0; i < _menuParent.childCount; i++)
            {
                var child = _menuParent.GetChild(i) as RectTransform;
                if (child == background || child == mapButton.transform ||
                    child == questsButton?.transform || child == settingsButton?.transform ||
                    child == messageButton?.transform)
                    items.Add(child);
            }

            var menu = new GameObject("Phone menu", typeof(RectTransform), typeof(CanvasGroup));
            menu.layer = gameObject.layer;
            _worldMenu = (RectTransform)menu.transform;
            _worldMenu.SetParent(display, false);
            _worldMenu.sizeDelta = background != null ? background.rect.size : display.rect.size;
            _displayGroup = menu.GetComponent<CanvasGroup>();

            _menuItems = items.ToArray();
            _menuSiblingIndices = new int[_menuItems.Length];
            for (int i = 0; i < _menuItems.Length; i++)
                _menuSiblingIndices[i] = _menuItems[i].GetSiblingIndex();

            foreach (var item in _menuItems)
                item.SetParent(_worldMenu, false);

            SetDisplayInteractive(false);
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
            for (int i = 0; i < _menuItems.Length; i++)
            {
                var item = _menuItems[i];
                item.SetParent(_menuParent, false);
                item.SetSiblingIndex(_menuSiblingIndices[i]);
            }
            Destroy(_worldMenu.gameObject);
            _worldMenu = null;
            _displayGroup = null;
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
