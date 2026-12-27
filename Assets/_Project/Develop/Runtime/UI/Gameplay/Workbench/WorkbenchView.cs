using _Project.Develop.Runtime.Configs.Meta.Weapon;
using System;
using System.Collections.Generic;
using _Project.Develop.Runtime.UI.Core;
using UnityEngine;
using UnityEngine.UI;
using T = _Project.Develop.Runtime.UI.Gameplay.Exo404Theme;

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
        private RawImage _modelImage;
        private WorkbenchModelPreview _modelPreview;
        private Material _screenGlass;
        private int _hoveredOffer = -1;
        private static readonly Color Ink = new(.93f, .87f, .71f, 1f);
        private static readonly Color Muted = new(.67f, .64f, .53f, 1f);
        private static readonly Color Gold = new(1f, .75f, .37f, 1f);
        private static readonly Color Installed = new(.56f, .78f, .61f, 1f);

        public event Action<bool> TabSelected;
        public event Action<int> ItemSelected;
        public event Action<int> ActionClicked;
        public event Action<int> ActionHovered;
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
            closeLabel.text = WorkbenchText.Close.Replace("   ", " ");

            weaponsTab.onClick.AddListener(() => TabSelected?.Invoke(false));
            suppliesTab.onClick.AddListener(() => TabSelected?.Invoke(true));
            close.onClick.AddListener(() => Closed?.Invoke());

            _monitor = !Mathf.Approximately(((RectTransform)actions[0].button.transform).sizeDelta.x, 0f);
            ApplyPixelTypography();
            CreateModelPreview();
            AddScreenGlass();
            var parent = (RectTransform)actions[0].button.transform.parent;
            _actionHeading = NewText(actions[0].label, parent, "Offer heading");
            _actionHeading.fontSize = _monitor ? 17 : 23;
            _actionHeading.fontStyle = FontStyle.Bold;
            _actionHeading.color = Gold;
            _actionHeading.alignment = TextAnchor.MiddleLeft;
            PlaceHeading(_actionHeading.rectTransform);
            PixelText(_actionHeading, _monitor ? 12 : 18);

            foreach (var row in actions)
                RegisterOfferRow(row);
        }

        private static readonly Dictionary<_Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType.WeaponType, Sprite> _weaponIcons = new();
        internal static Sprite WeaponIcon(_Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType.WeaponType type, Sprite fallback)
        {
            if (_weaponIcons.TryGetValue(type,out var icon) && icon) return icon;
            string name=type switch
            {
                _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType.WeaponType.Usp => "Iskra",
                _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType.WeaponType.Ak74 => "Rezon",
                _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType.WeaponType.Shotgun => "Prolom",
                _ => null
            };
            var tex=name==null?null:Resources.Load<Texture2D>("EXO404/Workbench_"+name);
            if(!tex) return T.WeaponIcon(type,fallback);
            icon=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            icon.name="Workbench profile "+name;
            _weaponIcons[type]=icon;
            return icon;
        }
        private static Font _pixelFont;
        internal static Font PixelFont => _pixelFont ? _pixelFont :
            (_pixelFont = Resources.Load<Font>("EXO404/PressStart2P-Regular") ?? T.Fallback);

        internal static void PixelText(Text t, int maxSize, int minSize = 8)
        {
            if (!t) return;
            t.font = PixelFont;
            t.fontStyle = FontStyle.Normal;
            t.fontSize = maxSize;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Min(minSize, maxSize);
            t.resizeTextMaxSize = maxSize;
            t.raycastTarget = false;
        }

        private void ApplyPixelTypography()
        {
            if (!_monitor) return;
            PixelText(headingLabel, 23);
            PixelText(weaponsLabel, 13);
            PixelText(suppliesLabel, 12);
            PixelText(magazineCapacityLabel, 11);
            PixelText(maximumSpreadLabel, 11);
            PixelText(closeLabel, 12);
            PixelText(balance, 16);
            PixelText(category, 13);
            PixelText(title, 21);
            PixelText(details, 12);
            foreach (var stat in stats) PixelText(stat.value, 20);
        }

        private static Font _awFont;
        internal static Font AwFont => _awFont ? _awFont : (_awFont = Resources.Load<Font>("EXO404/RobotoCondensed-Regular") ?? T.Label);
        internal static readonly Color Slate = new Color(.20f,.23f,.075f,.70f);
        internal static readonly Color ActiveSlate = new Color(.33f,.34f,.11f,.88f);
        internal static readonly Color Rule = new Color(.58f,.57f,.22f,.75f);
        internal static readonly Color Highlight = new Color(.94f,.89f,.43f,1f);
        internal static void FitAw(Text t, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft)
        {
            T.Fit(t,size,color,align);
            t.font=AwFont;
        }
        internal static void Frame(Transform parent, Color color)
        {
            foreach(Transform child in parent)
                if (child.name.EndsWith("rule",StringComparison.OrdinalIgnoreCase) && child.TryGetComponent<Image>(out var image))
                    image.color=color;
        }
        private void CreateModelPreview()
        {
            var go=new GameObject("Interactive weapon model",typeof(RectTransform),typeof(RawImage),typeof(WorkbenchModelPreview));
            go.layer=preview.gameObject.layer;
            var r=(RectTransform)go.transform;
            r.SetParent(preview.transform.parent,false);
            r.SetSiblingIndex(preview.transform.GetSiblingIndex()+1);
            r.anchorMin=preview.rectTransform.anchorMin;r.anchorMax=preview.rectTransform.anchorMax;
            r.pivot=preview.rectTransform.pivot;r.sizeDelta=preview.rectTransform.sizeDelta;r.anchoredPosition=preview.rectTransform.anchoredPosition;
            if(_monitor) SetBox(r,8,-154,336,280);
            _modelImage=go.GetComponent<RawImage>();
            _modelImage.raycastTarget=true;
            _modelPreview=go.GetComponent<WorkbenchModelPreview>();
            go.SetActive(false);
        }

        public void SetWeaponPreview(_Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType.WeaponType type, WeaponAttachments installed)
        {
            _modelPreview.SetWeapon(type,installed);
            bool ready=_modelPreview.Ready;
            _modelImage.gameObject.SetActive(ready);
            preview.enabled=!ready;
        }
        public void SetAttachmentHover(WeaponAttachments slot) => _modelPreview?.SetHover(slot);


        // The serialized monitor frame, original fonts, grid and rings remain intact.
        // Add a very soft glass/scanline layer above the content, never above the world.
        private void AddScreenGlass()
        {
            if (!_monitor) return;
            RawImage grid = null;
            foreach (var raw in GetComponentsInChildren<RawImage>(true))
                if (raw.name == "CRT grid") { grid = raw; break; }
            if (!grid || !grid.material || !grid.material.HasProperty("_Pattern")) return;
            var glass = Instantiate(grid, grid.transform.parent);
            glass.name = "Monitor glass";
            glass.transform.SetAsLastSibling();
            glass.raycastTarget = false;
            glass.color = Color.white;
            _screenGlass = new Material(grid.material);
            _screenGlass.SetFloat("_Pattern", 4f);
            glass.material = _screenGlass;
        }

        private void OnDestroy()
        {
            if (_screenGlass) Destroy(_screenGlass);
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
            if (!preview.enabled || hologramMaterial == null || preview.material != hologramMaterial)
                return;

            float phase = Time.unscaledTime;
            RectTransform image = preview.rectTransform;
            image.anchoredPosition = _previewRestPosition + Vector2.up * (4f * Mathf.Sin(phase * 1.45f));
            image.localRotation = Quaternion.Euler(0f, 0f, 1.8f * Mathf.Sin(phase * 0.82f));
        }

        public void SetCatalog(bool supplies, int count, int metal)
        {
            _showSupplies = supplies;
            _hoveredOffer = -1;
            SetAttachmentHover(WeaponAttachments.None);
            weaponsTab.interactable = supplies;
            suppliesTab.interactable = !supplies;
            balance.text = string.Format(WorkbenchText.Balance, metal).Replace("   ", " ");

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
            preview.enabled = true;
            if (!showStats && _modelImage) _modelImage.gameObject.SetActive(false);
            if (hologramMaterial != null)
            {
                preview.material = showStats ? hologramMaterial : null;
                preview.color = showStats ? _previewTint : Color.white;
                preview.rectTransform.anchoredPosition = _previewRestPosition;
                preview.rectTransform.localRotation = Quaternion.identity;
            }
            details.text = description.Replace("   ", " ");

            statsPanel.SetActive(showStats);
        }

        public void SetStat(int index, string value, float fraction)
        {
            stats[index].value.text = value;
            stats[index].fill.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
        }

        public void SetActionHeading(string label) => _actionHeading.text = label;

        internal void SetAction(int index, string caption, string effect, string status, bool available, bool installed, Insignia symbol)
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
            item.effect.color = Muted;
            item.status.text = status;
            item.status.color = installed ? Installed : available ? Gold : Muted;
            item.line.color = installed ? Installed : available ? Gold : new Color(.27f,.25f,.19f,.8f);
            if (_monitor)
            {
                FitOfferText(item.label, 12, 8, false);
                FitOfferText(item.effect, 10, 8, true);
                FitOfferText(item.status, 12, 8, status.Contains("\n"));
            }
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
                SetBox(item.label.rectTransform, 12f, -3f, 205f, 15f);
                SetBox(item.effect.rectTransform, 12f, -19f, 205f, 22f);
                SetBox(item.status.rectTransform, 224f, -4f, 96f, 36f);
                SetBox(item.line.rectTransform, 1f, -3f, 2f, 38f);
                // The prefab was authored for 59-pixel cards: resize all four rules
                // and the hover fill together with the actual 44-pixel row.
                ResizeOfferFrame(rt, 328f, 44f);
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
            if (_monitor)
            {
                PixelText(item.label, 14);
                PixelText(item.effect, 10);
                PixelText(item.status, 12);
            }

            var colors = item.button.colors;
            colors.normalColor = new Color(.86f, .82f, .71f, 1f);
            colors.highlightedColor = new Color(1f, .92f, .73f, 1f);
            colors.pressedColor = new Color(.74f, .62f, .44f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color(.57f, .55f, .48f, .83f);
            item.button.colors = colors;
            item.button.onClick.AddListener(() => ActionClicked?.Invoke(index));
            var hover = item.button.GetComponent<WorkbenchOfferHover>() ?? item.button.gameObject.AddComponent<WorkbenchOfferHover>();
            hover.Changed = entered =>
            {
                if (entered) { _hoveredOffer = index; ActionHovered?.Invoke(index); }
                else if (_hoveredOffer == index) { _hoveredOffer = -1; ActionHovered?.Invoke(-1); }
            };
            _offerRows.Add(item);
        }

        private static void FitOfferText(Text text, int upper, int lower, bool wrap)
        {
            text.resizeTextForBestFit = false;
            text.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            var size = text.rectTransform.rect.size;
            var settings = text.GetGenerationSettings(size);
            settings.resizeTextForBestFit = false;
            settings.horizontalOverflow = text.horizontalOverflow;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            for (int n = upper; n >= lower; n--)
            {
                settings.fontSize = n;
                float width = text.cachedTextGeneratorForLayout.GetPreferredWidth(text.text, settings) / text.pixelsPerUnit;
                float height = text.cachedTextGeneratorForLayout.GetPreferredHeight(text.text, settings) / text.pixelsPerUnit;
                if ((wrap || width <= size.x - 1f) && height <= size.y + 1f || n == lower)
                {
                    text.fontSize = n;
                    break;
                }
            }
        }

        private static void ResizeOfferFrame(RectTransform root, float width, float height)
        {
            var names = new[] { "Interaction highlight", "Top rule", "Left rule", "Bottom rule", "Right rule" };
            var boxes = new[] { new Vector4(0,0,width,height), new Vector4(0,0,width,1), new Vector4(0,0,1,height),
                new Vector4(0,-height+1,width,1), new Vector4(width-1,0,1,height) };
            for (int i=0;i<names.Length;i++)
                if (root.Find(names[i]) is RectTransform rect)
                {
                    var q=boxes[i];
                    SetBox(rect,q.x,q.y,q.z,q.w);
                    if (i>0 && rect.TryGetComponent<Image>(out var image))
                    {
                        image.color = new Color(.58f,.57f,.22f,.40f);
                        image.raycastTarget=false;
                    }
                }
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
