using System.Collections.Generic;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType;
using _Project.Develop.Runtime.UI.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace _Project.Develop.Runtime.UI.Gameplay.Arsenal
{
    public sealed class WeaponArsenalView : MonoBehaviour, IView
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform wheel;
        [SerializeField] private RectTransform segmentsRoot;
        [SerializeField] private Image centerBackground;
        [SerializeField] private TMP_Text weaponNameText;
        [SerializeField] private TMP_Text ammoText;
        [SerializeField] private WeaponArsenalSegmentView segmentTemplate;
        [SerializeField] private WeaponArsenalVisualConfig visualConfig;

        private readonly List<WeaponArsenalSegmentView> _segments = new();
        private readonly List<IWeapon> _weapons = new();

        private int _hoveredIndex = -1;
        private WeaponType? _equippedType;
        private Text _exoCode,_exoName,_exoAmmo,_exoCaption;
        private bool _opening;
        private void Update()
        {
            if (_opening && canvasGroup != null)
            {
                canvasGroup.alpha=Mathf.MoveTowards(canvasGroup.alpha,1f,Time.unscaledDeltaTime*8f);
                if(canvasGroup.alpha>=1f)_opening=false;
            }
        }

        public bool HasHoveredWeapon => _hoveredIndex >= 0 && _hoveredIndex < _weapons.Count;
        public IWeapon HoveredWeapon => _weapons[_hoveredIndex];

        private void Awake()
        {
            if (segmentTemplate != null)
                segmentTemplate.gameObject.SetActive(false);

            ApplyStaticVisuals();
            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                _opening=visible;
                canvasGroup.blocksRaycasts = visible;
                canvasGroup.interactable = visible;
            }

            gameObject.SetActive(visible);
        }

        public void Rebuild(IReadOnlyList<IWeapon> weapons, WeaponType? equippedType)
        {
            ApplyStaticVisuals();

            _equippedType = equippedType;
            _weapons.Clear();
            for (int i = 0; i < weapons.Count; i++)
                _weapons.Add(weapons[i]);

            ClearSegments();

            int count = _weapons.Count;
            if (count == 0 || segmentTemplate == null || visualConfig == null)
            {
                SetHoveredIndex(-1);
                return;
            }

            float fill = 1f / count;
            float step = 360f / count;
            Sprite segmentSprite = visualConfig.SegmentSprite;

            for (int i = 0; i < count; i++)
            {
                WeaponArsenalSegmentView segment = Instantiate(segmentTemplate, segmentsRoot);
                segment.gameObject.SetActive(true);
                segment.name = $"Segment_{i}";
                segment.Weapon = _weapons[i];
                segment.ApplyLayout(fill, i * step, visualConfig.IconDistance, visualConfig.IconSize, (visualConfig.CenterSize*.5f+6f)/(visualConfig.WheelSize*.5f));

                if (segment.Background != null)
                {
                    if (segmentSprite != null)
                        segment.Background.sprite = segmentSprite;
                    segment.Background.color = visualConfig.IdleSegmentColor;
                }

                if (segment.Icon != null)
                {
                    segment.Icon.sprite = Exo404Theme.WeaponIcon(_weapons[i].Type, _weapons[i].HudIconActive);
                    segment.Icon.enabled = segment.Icon.sprite != null;
                }

                _segments.Add(segment);
            }

            int initial = 0;
            if (equippedType.HasValue)
            {
                for (int i = 0; i < _weapons.Count; i++)
                {
                    if (_weapons[i].Type == equippedType.Value)
                    {
                        initial = i;
                        break;
                    }
                }
            }

            SetHoveredIndex(initial);
        }

        public void UpdateHoverFromScreenPosition(Vector2 screenPosition)
        {
            if (_weapons.Count == 0 || visualConfig == null)
            {
                SetHoveredIndex(-1);
                return;
            }

            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Vector2 delta = screenPosition - center;
            float deadZone = visualConfig.DeadZonePixels;
            if (delta.sqrMagnitude < deadZone * deadZone)
                return;

            float angle = Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg;
            if (angle < 0f)
                angle += 360f;

            float step = 360f / _weapons.Count;
            int index = Mathf.FloorToInt(angle / step) % _weapons.Count;
            SetHoveredIndex(index);
        }

        private void ApplyStaticVisuals()
        {
            if (visualConfig == null)
                return;

            if (wheel != null)
                wheel.sizeDelta = new Vector2(visualConfig.WheelSize, visualConfig.WheelSize);

            if (centerBackground != null)
            {
                centerBackground.rectTransform.sizeDelta =
                    new Vector2(visualConfig.CenterSize, visualConfig.CenterSize);
                centerBackground.color = visualConfig.CenterBackgroundColor;
                if (visualConfig.SegmentSprite != null)
                    centerBackground.sprite = visualConfig.SegmentSprite;
                if (_exoCode == null)
                {
                    var r=centerBackground.rectTransform;
                    float size=visualConfig.CenterSize;
                    _exoCode=Exo404Theme.TextAt(r,"EXO center index","",0,23,size,20,15,true,Exo404Theme.Dim,TextAnchor.MiddleCenter);
                    _exoName=Exo404Theme.TextAt(r,"EXO center name","",0,47,size,23,20,false,Exo404Theme.White,TextAnchor.MiddleCenter);
                    _exoAmmo=Exo404Theme.TextAt(r,"EXO center ammo","",0,75,size,53,55,true,Exo404Theme.White,TextAnchor.MiddleCenter);
                    _exoCaption=Exo404Theme.TextAt(r,"EXO center caption","\u0412 \u041c\u0410\u0413\u0410\u0417\u0418\u041d\u0415",0,133,size,21,11,false,Exo404Theme.Dim,TextAnchor.MiddleCenter);
                    if (weaponNameText != null) weaponNameText.enabled=false;
                    if (ammoText != null) ammoText.enabled=false;
                }
            }
        }

        private void SetHoveredIndex(int index)
        {
            _hoveredIndex = index;
            RefreshVisuals();
            RefreshCenter();
        }

        private void RefreshVisuals()
        {
            if (visualConfig == null)
                return;

            for (int i = 0; i < _segments.Count; i++)
            {
                WeaponArsenalSegmentView segment = _segments[i];
                bool hovered = i == _hoveredIndex;
                bool equipped = _equippedType.HasValue &&
                                segment.Weapon != null &&
                                segment.Weapon.Type == _equippedType.Value;

                segment.SetExoState(hovered,equipped);
                if (segment.Background != null)
                {
                    if (hovered)
                        segment.Background.color = visualConfig.HoverSegmentColor;
                    else if (equipped)
                        segment.Background.color = visualConfig.EquippedSegmentColor;
                    else
                        segment.Background.color = visualConfig.IdleSegmentColor;
                }
            }
        }

        private void RefreshCenter()
        {
            if (_hoveredIndex < 0 || _hoveredIndex >= _weapons.Count)
            {
                if (weaponNameText != null)
                    weaponNameText.text = string.Empty;
                if (ammoText != null)
                    ammoText.text = string.Empty;
                if(_exoCode != null){_exoCode.text=_exoName.text=_exoAmmo.text=string.Empty;}
                return;
            }

            IWeapon weapon = _weapons[_hoveredIndex];

            if (weaponNameText != null)
                weaponNameText.text = WeaponHudPresenter.DisplayName(weapon.Type);
            if (ammoText != null)
                ammoText.text = weapon.Ammo.ToString();
            if (_exoCode != null)
            {
                string display=WeaponHudPresenter.DisplayName(weapon.Type);
                int split=display.IndexOf(' ');
                _exoCode.text=split>0?display.Substring(0,split):string.Empty;
                _exoName.text=(split>0?display.Substring(split+1).Trim('\u00ab','\u00bb',' '):display).ToUpperInvariant();
                _exoAmmo.text=weapon.Ammo.ToString();
            }
        }

        private void ClearSegments()
        {
            for (int i = 0; i < _segments.Count; i++)
            {
                if (_segments[i] != null)
                    Destroy(_segments[i].gameObject);
            }

            _segments.Clear();
        }
    }
}
