using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon;
using _Project.Develop.Runtime.UI.Core;
using UnityEngine;
using UnityEngine.UI;

namespace _Project.Develop.Runtime.UI.Gameplay.Arsenal
{
    public sealed class WeaponArsenalSegmentView : MonoBehaviour, IView
    {
        [SerializeField] private Image background;
        [SerializeField] private Image icon;

        public Image Background => background;
        public Image Icon => icon;
        public IWeapon Weapon { get; set; }
        private Exo404ArcGraphic _sector;
        private Text _label;
        private Text _code;
        public void SetExoState(bool active,bool equipped)
        {
            _sector?.SetSelection(active,equipped);
            if(icon != null) icon.color=active?new Color(1f,.96f,.80f,1):Exo404Theme.White;
            if(_label != null) _label.color=active?Exo404Theme.Amber:Exo404Theme.White;
            if(_code != null) _code.color=active?Exo404Theme.Amber:Exo404Theme.Dim;
        }

        public void ApplyLayout(float fillAmount, float rotationDegrees, float iconDistance, float iconSize, float innerRatio = .42f)
        {
            RectTransform root = (RectTransform)transform;
            root.localRotation = Quaternion.Euler(0f, 0f, -rotationDegrees);

            if (background != null)
            {
                background.type = Image.Type.Filled;
                background.fillMethod = Image.FillMethod.Radial360;
                background.fillOrigin = (int)Image.Origin360.Top;
                background.fillClockwise = true;
                background.fillAmount = fillAmount;
            }

            // The old solid wedge stays serialized for compatibility but is not rendered.
            if (background != null) background.enabled = false;
            var sectorRect = Exo404Theme.Rect("EXO sector",root,Vector2.zero,Vector2.zero,Vector2.zero,new Vector2(.5f,.5f));
            sectorRect.anchorMin=Vector2.zero;sectorRect.anchorMax=Vector2.one;sectorRect.offsetMin=sectorRect.offsetMax=Vector2.zero;
            sectorRect.SetAsFirstSibling();
            _sector=sectorRect.gameObject.AddComponent<Exo404ArcGraphic>();
            _sector.ConfigureSector(fillAmount*360f,innerRatio);
            if (icon == null) return;

            RectTransform iconRect = icon.rectTransform;
            iconRect.sizeDelta = new Vector2(iconSize * 1.30f, iconSize * .65f);
            icon.preserveAspect=true;

            float halfStepDegrees = fillAmount * 180f;
            float midAngle = halfStepDegrees * Mathf.Deg2Rad;
            iconRect.anchoredPosition = new Vector2(Mathf.Sin(midAngle), Mathf.Cos(midAngle)) * iconDistance;
            iconRect.localRotation = Quaternion.Euler(0f, 0f, rotationDegrees);
            string display=WeaponHudPresenter.DisplayName(Weapon.Type);
            int split=display.IndexOf(' ');
            string code=split>0?display.Substring(0,split):string.Empty;
            string label=split>0?display.Substring(split+1).Trim('\u00ab','\u00bb',' '):display;
            var lr=Exo404Theme.Rect("EXO weapon name",iconRect,new Vector2(145,23),new Vector2(0,-2),new Vector2(.5f,0),new Vector2(.5f,1));
            _label=lr.gameObject.AddComponent<Text>();_label.font=Exo404Theme.Label ?? Exo404Theme.Fallback;_label.fontSize=16;_label.alignment=TextAnchor.MiddleCenter;_label.text=label.ToUpperInvariant();_label.raycastTarget=false;
            var cr=Exo404Theme.Rect("EXO weapon index",iconRect,new Vector2(145,18),new Vector2(0,-25),new Vector2(.5f,0),new Vector2(.5f,1));
            _code=cr.gameObject.AddComponent<Text>();_code.font=Exo404Theme.Digits ?? Exo404Theme.Fallback;_code.fontSize=15;_code.alignment=TextAnchor.MiddleCenter;_code.text=code;_code.raycastTarget=false;
        }
    }
}
