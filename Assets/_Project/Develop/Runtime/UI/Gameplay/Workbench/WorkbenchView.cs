using _Project.Develop.Runtime.Configs.Meta.Weapon;
using System;
using System.Collections.Generic;
using _Project.Develop.Runtime.UI.Core;
using UnityEngine;
using UnityEngine.UI;

namespace _Project.Develop.Runtime.UI.Gameplay.Workbench
{
    public sealed class WorkbenchView : MonoBehaviour, IView
    {
        [Serializable]
        private class ActionRow
        {
            public Button button;
            public Text label;
            public Text status;
            [NonSerialized] public Text effect;
            [NonSerialized] public Image line;
        }

        [Serializable]
        private class StatRow
        {
            public Text value;
            public RectTransform fill;
        }

        [Serializable]
        private class SupplyArtwork
        {
            public SupplyType type;
            public Sprite icon;
        }

        [SerializeField] private Text headingLabel;
        [SerializeField] private Text weaponsLabel;
        [SerializeField] private Text suppliesLabel;
        [SerializeField] private Text magazineCapacityLabel;
        [SerializeField] private Text maximumSpreadLabel;
        [SerializeField] private Text closeLabel;

        [SerializeField] private Button weaponsTab;
        [SerializeField] private Button suppliesTab;
        [SerializeField] private Button close;
        [SerializeField] private WorkbenchRowView rowTemplate;

        [SerializeField] private Text balance;
        [SerializeField] private Text category;
        [SerializeField] private Text title;
        [SerializeField] private Image preview;
        [SerializeField] private Text details;
        [SerializeField] private Material hologramMaterial;
        [SerializeField] private Material monitorIconMaterial;
        [SerializeField] private CanvasGroup monitorControls;
        [SerializeField] private SupplyArtwork[] supplyArtwork = Array.Empty<SupplyArtwork>();

        [SerializeField] private GameObject statsPanel;
        [SerializeField] private StatRow[] stats;
        [SerializeField] private ActionRow[] actions;

        private readonly List<WorkbenchRowView> _rows = new();
        private Vector2 _previewRestPosition;
        private Color _previewTint;
        private bool _showSupplies;
        private readonly List<ActionRow> _offerRows = new(6);
        private Text _actionHeading;
        private bool _monitor;
        private static readonly Color Ink = new(.93f, .87f, .71f, 1f);
        private static readonly Color Muted = new(.67f, .64f, .53f, 1f);
        private static readonly Color Gold = new(1f, .75f, .37f, 1f);
        private static readonly Color Installed = new(.56f, .78f, .61f, 1f);

        public event Action<bool> TabSelected;
        public event Action<int> ItemSelected;
        public event Action<int> ActionClicked;
        public event Action Closed;

        private void Awake()
        {
            _previewRestPosition = preview.rectTransform.anchoredPosition;
            _previewTint = preview.color;
            headingLabel.text = WorkbenchText.Heading;
            weaponsLabel.text = WorkbenchText.Weapons;
            suppliesLabel.text = WorkbenchText.Supplies;
            magazineCapacityLabel.text = WorkbenchText.MagazineCapacity;
            maximumSpreadLabel.text = WorkbenchText.MaximumSpread;
            closeLabel.text = WorkbenchText.Close;

            weaponsTab.onClick.AddListener(() => TabSelected?.Invoke(false));
            suppliesTab.onClick.AddListener(() => TabSelected?.Invoke(true));
            close.onClick.AddListener(() => Closed?.Invoke());

            _monitor = !Mathf.Approximately(((RectTransform)actions[0].button.transform).sizeDelta.x, 0f);
            var parent = (RectTransform)actions[0].button.transform.parent;
            _actionHeading = NewText(actions[0].label, parent, "Offer heading");
            _actionHeading.fontSize = _monitor ? 17 : 23;
            _actionHeading.fontStyle = FontStyle.Bold;
            _actionHeading.color = Gold;
            _actionHeading.alignment = TextAnchor.MiddleLeft;
            PlaceHeading(_actionHeading.rectTransform);

            foreach (var row in actions)
                RegisterOfferRow(row);
        }

        public void SetVisible(bool visible) => gameObject.SetActive(visible);

        public void SetInteractive(bool interactive)
        {
            if (monitorControls != null)
            {
                monitorControls.interactable = interactive;
                monitorControls.blocksRaycasts = interactive;
            }
        }

        private void Update()
        {
            if (hologramMaterial == null || preview.material != hologramMaterial)
                return;

            float phase = Time.unscaledTime;
            RectTransform image = preview.rectTransform;
            image.anchoredPosition = _previewRestPosition + Vector2.up * (4f * Mathf.Sin(phase * 1.45f));
            image.localRotation = Quaternion.Euler(0f, 0f, 1.8f * Mathf.Sin(phase * 0.82f));
        }

        public void SetCatalog(bool supplies, int count, int metal)
        {
            _showSupplies = supplies;
            weaponsTab.interactable = supplies;
            suppliesTab.interactable = !supplies;
            balance.text = string.Format(WorkbenchText.Balance, metal);

            while (_rows.Count < count)
            {
                int index = _rows.Count;
                WorkbenchRowView row = Instantiate(rowTemplate, rowTemplate.transform.parent);
                row.Button.onClick.AddListener(() => ItemSelected?.Invoke(index));
                _rows.Add(row);
            }

            for (int i = 0; i < _rows.Count; i++)
                _rows[i].gameObject.SetActive(i < count);
        }

        public Sprite GetSupplyIcon(WorkbenchSupply supply)
        {
            foreach (SupplyArtwork art in supplyArtwork)
                if (art.type == supply.type && art.icon != null)
                    return art.icon;

            return supply.icon;
        }

        public void SetItem(int index, string label, string detail, Sprite icon, bool selected)
        {
            WorkbenchRowView row = _rows[index];
            row.Display(label, detail, icon, selected);
            if (monitorIconMaterial != null)
                row.SetIconStyle(_showSupplies ? null : monitorIconMaterial, _showSupplies ? Color.white : rowTemplate.IconTint);
        }

        public void SetDetail(string group, string name, Sprite icon, string description, bool showStats)
        {
            category.text = group;
            title.text = name;
            preview.sprite = icon;
            if (hologramMaterial != null)
            {
                preview.material = showStats ? hologramMaterial : null;
                preview.color = showStats ? _previewTint : Color.white;
                preview.rectTransform.anchoredPosition = _previewRestPosition;
                preview.rectTransform.localRotation = Quaternion.identity;
            }
            details.text = description;

            statsPanel.SetActive(showStats);
        }

        public void SetStat(int index, string value, float fraction)
        {
            stats[index].value.text = value;
            stats[index].fill.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
        }

        public void SetActionHeading(string label) => _actionHeading.text = label;

        public void SetAction(int index, string caption, string effect, string status, bool available, bool installed)
        {
            while (index >= _offerRows.Count)
            {
                var source = actions[0];
                var b = Instantiate(source.button, source.button.transform.parent);
                b.name = "Attachment offer " + (_offerRows.Count + 1);
                var t = b.transform;
                var row = new ActionRow {
                    button = b, label = t.Find(source.label.name).GetComponent<Text>(),
                    status = t.Find(source.status.name).GetComponent<Text>()
                };
                var extra = t.Find("Effect");
                if (extra != null) row.effect = extra.GetComponent<Text>();
                var oldLine = t.Find("Status marker");
                if (oldLine != null) row.line = oldLine.GetComponent<Image>();
                b.onClick = new Button.ButtonClickedEvent();
                RegisterOfferRow(row);
            }

            ActionRow item = _offerRows[index];
            item.button.gameObject.SetActive(true);
            item.button.interactable = available;
            item.label.text = caption;
            item.label.color = available || installed ? Ink : Muted;
            item.effect.text = effect;
            item.effect.color = installed ? Installed : Muted;
            item.status.text = status;
            item.status.color = installed ? Installed : available ? Gold : Muted;
            item.line.color = installed ? Installed : available ? Gold : new Color(.27f,.25f,.19f,.8f);
        }

        public void SetActionCount(int count)
        {
            for (int i = count; i < _offerRows.Count; i++)
                _offerRows[i].button.gameObject.SetActive(false);
        }

        private void RegisterOfferRow(ActionRow item)
        {
            int index = _offerRows.Count;
            var rt = (RectTransform)item.button.transform;
            item.effect ??= NewText(item.status, rt, "Effect");
            if (item.line == null)
            {
                var indicator = new GameObject("Status marker", typeof(RectTransform), typeof(Image));
                indicator.layer = item.button.gameObject.layer;
                indicator.transform.SetParent(rt, false);
                item.line = indicator.GetComponent<Image>();
                item.line.raycastTarget = false;
            }
            if (_monitor)
            {
                SetBox(rt, 366f, -216f - index * 48f, 328f, 44f);
                SetBox(item.label.rectTransform, 12f, -1f, 211f, 23f);
                SetBox(item.effect.rectTransform, 12f, -22f, 210f, 19f);
                SetBox(item.status.rectTransform, 226f, -2f, 92f, 39f);
                SetBox(item.line.rectTransform, 1f, -3f, 3f, 38f);
            }
            else
            {
                float top = .399f - index * .063f;
                Stretch(rt, new Vector2(.06f, top - .058f), new Vector2(.98f, top));
                Stretch(item.label.rectTransform, new Vector2(.04f, .49f), new Vector2(.69f, .96f));
                Stretch(item.effect.rectTransform, new Vector2(.04f, .04f), new Vector2(.69f, .47f));
                Stretch(item.status.rectTransform, new Vector2(.70f, .02f), new Vector2(.97f, .98f));
                Stretch(item.line.rectTransform, new Vector2(0f, .09f), new Vector2(.008f, .91f));
            }

            item.label.fontSize = _monitor ? 20 : 26;
            item.effect.fontSize = _monitor ? 16 : 20;
            item.status.fontSize = _monitor ? 15 : 19;
            item.label.alignment = item.effect.alignment = TextAnchor.MiddleLeft;
            item.status.alignment = TextAnchor.MiddleRight;
            item.label.resizeTextForBestFit = item.effect.resizeTextForBestFit = item.status.resizeTextForBestFit = false;
            item.status.horizontalOverflow = HorizontalWrapMode.Overflow;
            item.status.verticalOverflow = VerticalWrapMode.Overflow;
            item.label.raycastTarget = item.effect.raycastTarget = item.status.raycastTarget = false;

            var colors = item.button.colors;
            colors.normalColor = new Color(.86f, .82f, .71f, 1f);
            colors.highlightedColor = new Color(1f, .92f, .73f, 1f);
            colors.pressedColor = new Color(.74f, .62f, .44f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color(.57f, .55f, .48f, .83f);
            item.button.colors = colors;
            item.button.onClick.AddListener(() => ActionClicked?.Invoke(index));
            _offerRows.Add(item);
        }

        private void PlaceHeading(RectTransform r)
        {
            if (_monitor) SetBox(r, 370f, -192f, 310f, 19f);
            else Stretch(r, new Vector2(.06f, .405f), new Vector2(.98f, .445f));
        }

        private Text NewText(Text source, RectTransform parent, string label)
        {
            var t = Instantiate(source, parent);
            t.name = label;
            t.raycastTarget = false;
            return t;
        }

        private static void Stretch(RectTransform r, Vector2 min, Vector2 max)
        {
            r.anchorMin = min; r.anchorMax = max;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        private static void SetBox(RectTransform r, float x, float y, float width, float height)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(width, height);
        }
    }
}
