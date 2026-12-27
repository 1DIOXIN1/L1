using UnityEngine;
using UnityEngine.UI;
using _Project.Develop.Runtime.UI.Core;
using _Project.Develop.Runtime.Gameplay.Features.Main.Interactables;
using static _Project.Develop.Runtime.UI.Gameplay.Exo404Theme;

namespace _Project.Develop.Runtime.UI.Gameplay.Interaction
{
    public sealed class InteractionHintView : MonoBehaviour, IView
    {
        private Text _label;
        private Image _icon;
        public void SetVisible(bool visible) => gameObject.SetActive(visible);
        public void SetFocus(IInteractable focus)
        {
            if (focus == null) { SetVisible(false); return; }
            if (!_label) Build();
            (Insignia symbol,string action)=focus switch
            {
                SwingDoorInteractable => (Insignia.Door,"Открыть дверь"),
                VentHatchInteractable => (Insignia.Vent,"Откинуть решётку"),
                WorkbenchInteractable => (Insignia.Forge,"Верстак"),
                RadioInteractable => (Insignia.Signal,"Включить рацию"),
                StealItemInteractable => (Insignia.Hand,"Забрать"),
                _ => (Insignia.Hand,"Взаимодействовать")
            };
            _icon.sprite=Symbol(symbol);
            _label.text=action;
            SetVisible(true);
        }
        private void Build()
        {
            var root=(RectTransform)transform;
            foreach(Transform old in root) old.gameObject.SetActive(false);
            if(TryGetComponent<Graphic>(out var graphic)) graphic.enabled=false;
            root.pivot=root.anchorMax=root.anchorMin=Vector2.one*.5f;
            root.anchoredPosition=new Vector2(0,-143);
            root.localScale=Vector3.one;
            root.sizeDelta=new Vector2(301,54);
            
            Line(root,"Index",10,47,38,2,Amber);
            PlateAt(root,"Key",7,7,41,40,Alpha(Ink,.32f));
            TextAt(root,"Input","F",7,6,41,40,29,true,Amber,TextAnchor.MiddleCenter);
            _icon=Glyph(root,Insignia.Hand,60,12,30,Amber);
            _label=TextAt(root,"Action label","",102,4,191,46,19,false,White);
            Fit(_label,19,White);
            _label.gameObject.AddComponent<Shadow>().effectColor=new Color(0,0,0,.9f);
        }
    }
}

