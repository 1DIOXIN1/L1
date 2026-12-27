using System;
using static _Project.Develop.Runtime.UI.Gameplay.Exo404Theme;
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

        private static TMP_FontAsset _uiFont;
        private Material _tabletGrid, _tabletGlass;
        private static readonly Color White = new Color(.94f,.89f,.52f,1f);
        private static readonly Color Amber = new Color(.98f,.85f,.37f,1f);
        private static readonly Color Dim = new Color(.72f,.70f,.43f,1f);
        private static readonly Color Ink = new Color(.07f,.09f,.065f,1f);

        private static Text ScreenTextAt(Transform parent,string name,string text,float x,float y,float w,float h,
            int size,bool digits,Color color,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var label=Exo404Theme.TextAt(parent,name,text,x,y,w,h,size,digits,color,align);
            Workbench.WorkbenchView.PixelText(label,size);
            return label;
        }

        private void AddDisplayLayer(RectTransform parent,Vector2 size,bool glass)
        {
            var shader=Shader.Find("REMNANT/UI/Workbench Monitor");
            if (!shader) return;
            var image=MakeRect(parent,glass?"Tablet glass":"Tablet CRT grid",size,Vector2.zero).gameObject.AddComponent<RawImage>();
            image.raycastTarget=false;
            image.color=glass?Color.white:new Color(.67f,.69f,.29f,1);
            var material=new Material(shader);
            material.SetFloat("_Pattern",glass?6f:5f);
            image.material=material;
            if(glass) _tabletGlass=material; else _tabletGrid=material;
        }
        public bool IsLandscape => _home != null;
        private static void Caption(TMP_Text t, int size, Color tint)
        {
            if (!_uiFont) _uiFont=TMP_FontAsset.CreateFontAsset(Workbench.WorkbenchView.PixelFont);
            if (_uiFont) t.font=_uiFont;
            t.color=tint;
            t.fontStyle=FontStyles.Normal;
            t.enableAutoSizing=false;
            t.fontSize=size;
            t.raycastTarget=false;
        }

        public void RefreshQuestStyle()
        {
            if (!IsLandscape || !questsPanel) return;
            foreach (var t in questsPanel.GetComponentsInChildren<TMP_Text>(true))
            {
                bool header=t.name=="MissionTitle";
                Caption(t,header?20:17,header?Amber:White);
                t.alignment=TextAlignmentOptions.MidlineLeft;
                t.enableWordWrapping=true;
            }
        }

        private RectTransform _worldMenu;
        private CanvasGroup _displayGroup;
        private readonly List<MountedRect> _mounts = new();
        private readonly List<(GameObject item, bool active)> _hidden = new();
        private readonly List<(PhoneTab tab, Image marker)> _indicators = new();
        private RectTransform _home;
        private RectTransform _settingsCard;
        private PhoneTab _currentTab;
        private Text _pageTitle;
        private ScrollRect _questScroll;
        private readonly List<RectTransform> _panelDecor = new();
        private RectTransform _mapSummary;
        private Text _mapAvailability;
        private Image _mapAvailabilityBar;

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

        private static void Skin(Button button, Color idle)
        {
            var image=button.GetComponent<Image>();
            button.targetGraphic=image;
            image.overrideSprite=null;
            image.preserveAspect=false;
            image.sprite=null; image.type=Image.Type.Simple; image.color=Color.white;
            image.raycastTarget=true;
            ButtonTone(button,idle,new Color32(115,113,48,220),new Color32(54,58,25,220));
        }

        private void MountLandscape(RectTransform background, Button[] buttons, Vector2 size)
        {
            foreach (var panel in new[] { mapPanel, questsPanel, settingsPanel, messagePanel })
                if (panel) Remember((RectTransform)panel.transform);
            HideWhileMounted(background);
            var menu=_worldMenu;
            float w=size.x, h=size.y;
            Draw(menu,"Slate",size,Vector2.zero,new Color32(18,23,17,255));
            AddDisplayLayer(menu,size,false);
            Line(menu,"Rail",0,66,234,h-119,new Color32(20,25,18,235));
            Line(menu,"Spine",233,66,1,h-119,Workbench.WorkbenchView.Rule);
            Line(menu,"Terminal header",0,0,w,64,new Color32(37,44,21,245));
            Line(menu,"Header rule",0,63,w,1,Workbench.WorkbenchView.Rule);
            Glyph(menu,Insignia.Crest,17,14,34,Amber);
            ScreenTextAt(menu,"Identity","R/404",64,10,152,44,22,false,Amber);
            Line(menu,"Header separator",233,10,1,44,Workbench.WorkbenchView.Rule);
            _pageTitle=ScreenTextAt(menu,"Section","",253,10,w-420,44,22,false,White);
            ScreenTextAt(menu,"Terminal code","REMNANT",w-162,13,143,36,13,false,Dim,TextAnchor.MiddleRight);
            _pageTitle.font=Workbench.WorkbenchView.PixelFont;
            var tabs=new[] {PhoneTab.Map,PhoneTab.Quests,PhoneTab.Settings,PhoneTab.Message};
            var titles=new[] {"\u041a\u0430\u0440\u0442\u0430","\u0417\u0430\u0434\u0430\u043d\u0438\u044f","\u041d\u0430\u0441\u0442\u0440\u043e\u0439\u043a\u0438","\u0421\u0432\u044f\u0437\u044c"};
            var symbols=new[]{Insignia.Map,Insignia.Tasks,Insignia.Sliders,Insignia.Signal};
            foreach(var b in buttons) if(b) Remember((RectTransform)b.transform);
            for (int i=0;i<buttons.Length;i++)
            {
                var b=buttons[i];
                if (!b) continue;
                float y=82+i*78;
                var r=(RectTransform)b.transform;
                foreach(Transform old in r) HideWhileMounted(old);
                r.SetParent(menu,false);
                Center(r,new Vector2(206,72),new Vector2(113-w/2,h/2-y-36));
                Skin(b,Workbench.WorkbenchView.Slate);
                Line(menu,"Tab edge",10,y,206,1,Workbench.WorkbenchView.Rule);
                Line(menu,"Tab edge",10,y+71,206,1,Workbench.WorkbenchView.Rule);
                Line(menu,"Tab edge",10,y,1,72,Workbench.WorkbenchView.Rule);
                Line(menu,"Tab edge",215,y,1,72,Workbench.WorkbenchView.Rule);
                var active=Line(menu,"Selection",10,y,206,72,Workbench.WorkbenchView.ActiveSlate);
                var a=active.transform;
                Line(a,"Selected top",0,0,206,2,Workbench.WorkbenchView.Highlight);
                Line(a,"Selected bottom",0,70,206,2,Workbench.WorkbenchView.Highlight);
                Line(a,"Selected left",0,0,2,72,Workbench.WorkbenchView.Highlight);
                Line(a,"Selected right",204,0,2,72,Workbench.WorkbenchView.Highlight);
                _indicators.Add((tabs[i],active));
                Glyph(menu,symbols[i],23,y+17,38,White);
                var label=ScreenTextAt(menu,titles[i],titles[i],69,y+7,146,58,16,false,White);
                label.font=Workbench.WorkbenchView.PixelFont;
            }
            _mapSummary=MakeRect(menu,"Map availability",new Vector2(206,112),new Vector2(113-w/2,112-h/2));
            Line(_mapSummary,"Summary surface",0,0,206,112,new Color32(35,42,19,220));
            Border(_mapSummary,new Vector2(206,112),0,0,Workbench.WorkbenchView.Rule);
            CornerMarks(_mapSummary,new Vector2(206,112),0,0,Workbench.WorkbenchView.Rule);
            ScreenTextAt(_mapSummary,"Availability caption","\u041e\u0442\u043a\u0440\u044b\u0442\u043e",12,8,182,28,12,false,Dim);
            _mapAvailability=ScreenTextAt(_mapSummary,"Availability count","",12,36,182,45,24,false,White);
            Line(_mapSummary,"Availability track",12,90,182,5,Workbench.WorkbenchView.Rule);
            _mapAvailabilityBar=Line(_mapSummary,"Availability progress",12,90,182,5,Amber);
            Line(menu,"Bottom strip",0,h-50,w,50,new Color32(44,49,22,242));
            Line(menu,"Bottom line",0,h-50,w,1,Workbench.WorkbenchView.Rule);
            Line(menu,"Key",15,h-40,36,30,White);
            ScreenTextAt(menu,"Key cap","N",15,h-40,36,30,16,true,Ink,TextAnchor.MiddleCenter);
            var dismiss=ScreenTextAt(menu,"Dismiss","\u0417\u0430\u043a\u0440\u044b\u0442\u044c",63,h-47,160,40,16,false,White);
            dismiss.font=Workbench.WorkbenchView.PixelFont;
            var bodySize=new Vector2(w-258,h-130);
            var body=MakeRect(menu,"Display area",bodySize,new Vector2(117,-7));
            Draw(body,"Backdrop",bodySize,Vector2.zero,new Color32(22,28,17,230));
            Border(body,bodySize,0,0,Workbench.WorkbenchView.Rule);
            _home=MakeRect(body,"Home",bodySize,Vector2.zero);
            Glyph(_home,Insignia.Crest,bodySize.x/2-48,bodySize.y/2-48,96,Dim);
            LayoutMap(body,bodySize);
            LayoutQuests(body,bodySize);
            LayoutSettings(body,bodySize);
            if (messagePanel)
            {
                var rect=(RectTransform)messagePanel.transform;
                var original=rect.rect.size;
                rect.SetParent(body,false);
                Center(rect,original,Vector2.zero,Fit(original,bodySize-new Vector2(32,32)));
            }
            AddDisplayLayer(menu,size,true);
        }

        private static void Border(Transform parent,Vector2 size,float x,float y,Color color)
        {
            Line(parent,"Frame top",x,y,size.x,1,color);
            Line(parent,"Frame bottom",x,y+size.y-1,size.x,1,color);
            Line(parent,"Frame left",x,y,1,size.y,color);
            Line(parent,"Frame right",x+size.x-1,y,1,size.y,color);
        }

        private static void CornerMarks(Transform parent,Vector2 size,float x,float y,Color color)
        {
            const float length=15, weight=2;
            foreach (float cx in new[]{x,x+size.x-length})
                foreach (float cy in new[]{y,y+size.y-weight})
                    Line(parent,"Corner horizontal",cx,cy,length,weight,color);
            foreach (float cx in new[]{x,x+size.x-weight})
                foreach (float cy in new[]{y,y+size.y-length})
                    Line(parent,"Corner vertical",cx,cy,weight,length,color);
        }

        private void LayoutMap(RectTransform body, Vector2 size)
        {
            if (!mapPanel) return;
            var map=(RectTransform)mapPanel.transform;
            map.SetParent(body,false);
            Center(map,size,Vector2.zero);
            foreach (var n in new[]{"Image","Text (TMP)","SettingsButton (1)","QuestsButton (1)","MapButton (1)"})
                HideWhileMounted(map.Find(n));
            var plotSize=new Vector2(size.x-22,size.y-52);
            var art=map.Find("District") as RectTransform;
            if (!art)
            {
                art=MakeRect(map,"District",plotSize,new Vector2(0,13));
                _panelDecor.Add(art);
            }
            Center(art,plotSize,new Vector2(0,13));
            art.SetAsFirstSibling();
            var paper=art.GetComponent<RawImage>() ?? art.gameObject.AddComponent<RawImage>();
            paper.texture=Exo404Theme.Texture("Sector");
            paper.color=new Color32(242,236,149,255);
            paper.raycastTarget=false;
            // Delimit the map without taking any pointer events away from the destination controls.
            var chrome=MakeRect(map,"Sector map frame",size,Vector2.zero);
            _panelDecor.Add(chrome);
            Border(chrome,plotSize,11,13,Workbench.WorkbenchView.Rule);
            CornerMarks(chrome,plotSize,11,13,Amber);
            for (int i=1;i<12;i++)
            {
                float x=11+plotSize.x*i/12;
                Line(chrome,"Coordinate tick",x,13,1,i%3==0?8:4,Dim);
                Line(chrome,"Coordinate tick",x,13+plotSize.y-4,1,4,Dim);
            }
            Line(chrome,"Legend separator",11,size.y-33,size.x-22,1,Workbench.WorkbenchView.Rule);
            Line(chrome,"Open key",17,size.y-23,9,9,Amber);
            ScreenTextAt(chrome,"Open label","\u0414\u043e\u0441\u0442\u0443\u043f\u043d\u043e",33,size.y-31,160,29,12,false,White);
            Line(chrome,"Locked key",187,size.y-23,9,9,Dim);
            ScreenTextAt(chrome,"Locked label","\u0417\u0430\u043a\u0440\u044b\u0442\u043e",203,size.y-31,140,29,12,false,Dim);
            ScreenTextAt(chrome,"Map action","\u0412\u044b\u0431\u043e\u0440 \u043b\u043e\u043a\u0430\u0446\u0438\u0438",size.x-245,size.y-31,228,29,12,false,White,TextAnchor.MiddleRight);
            PlaceDestination(map,"YardButton",plotSize,.214f,.27f,Insignia.Yard);
            PlaceDestination(map,"SchoolButton",plotSize,.761f,.29f,Insignia.School);
            PlaceDestination(map,"HubButton",plotSize,.464f,.73f,Insignia.Home);
            RefreshMapStyle();
        }

        private void PlaceDestination(RectTransform map,string id,Vector2 area,float x,float y,Insignia symbol)
        {
            if(map.Find(id) is not RectTransform r) return;
            Remember(r);
            Center(r,new Vector2(198,72),new Vector2(area.x*(x-.5f),area.y*(.5f-y)+13));
            var button=r.GetComponent<Button>();
            var tint=symbol==Insignia.Home?Amber:White;
            Skin(button,symbol==Insignia.Home?Workbench.WorkbenchView.ActiveSlate:Workbench.WorkbenchView.Slate);
            var label=r.GetComponentInChildren<TMP_Text>(true);
            foreach(Transform child in r)
                if ((!label || (child!=label.transform && !label.transform.IsChildOf(child))) && child.name!="Terminal marker")
                    HideWhileMounted(child);
            var marker=r.Find("Terminal marker") as RectTransform;
            if(!marker)
            {
                marker=MakeRect(r,"Terminal marker",new Vector2(198,72),Vector2.zero);
                _panelDecor.Add(marker);
                marker.SetAsFirstSibling();
                Glyph(marker,symbol,11,18,33,tint);
                Line(marker,"Icon rule",53,10,1,52,Workbench.WorkbenchView.Rule);
                Border(marker,new Vector2(198,72),0,0,Workbench.WorkbenchView.Rule);
                CornerMarks(marker,new Vector2(198,72),0,0,Amber);
                ScreenTextAt(marker,"Access state","",63,39,126,25,10,false,Amber);
                if (!label)
                    ScreenTextAt(marker,"Fallback label",symbol==Insignia.Home?"\u041c\u0435\u0442\u0440\u043e":id,63,5,126,31,16,false,White);
            }
            if (!label) return;
            Remember(label.rectTransform);
            Caption(label,16,tint);
            label.gameObject.SetActive(true);
            label.margin=Vector4.zero;
            label.alignment=TextAlignmentOptions.MidlineLeft;
            label.enableAutoSizing=true;
            label.fontSizeMin=10;
            label.fontSizeMax=16;
            Center(label.rectTransform,new Vector2(128,29),new Vector2(29,13));
            label.transform.SetAsLastSibling();
        }

        public void RefreshMapStyle()
        {
            if(!IsLandscape || !mapPanel) return;
            int total=0,opened=0;
            foreach(var id in new[]{"YardButton","SchoolButton","HubButton"})
            {
                var r=mapPanel.transform.Find(id);
                if(!r) continue;
                var marker=r.Find("Terminal marker");
                if(!marker) continue;
                var button=r.GetComponent<Button>();
                bool hub=id=="HubButton", available=button.interactable;
                if(!hub){ total++; if(available) opened++; }
                var status=marker.Find("Access state")?.GetComponent<Text>();
                if(status)
                {
                    status.text=hub?"\u0411\u0430\u0437\u0430":available?"\u041e\u0442\u043a\u0440\u044b\u0442\u043e":"\u0417\u0430\u043a\u0440\u044b\u0442\u043e";
                    status.color=available?Amber:Dim;
                }
                var label=r.GetComponentInChildren<TMP_Text>(true);
                if(label) label.color=available?White:Dim;
                foreach(Transform child in marker)
                    if(child.name.StartsWith("Corner") && child.TryGetComponent<Image>(out var line))
                        line.color=available?Amber:Dim;
            }
            if (_mapAvailability) _mapAvailability.text=opened+" / "+total;
            if (_mapAvailabilityBar) _mapAvailabilityBar.rectTransform.sizeDelta=new Vector2(total>0?182f*opened/total:0,5);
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

            var qs=quests.rect.size;
            var questChrome=MakeRect(quests,"Quest frame",qs,Vector2.zero);
            _panelDecor.Add(questChrome);
            Border(questChrome,qs,0,0,Workbench.WorkbenchView.Rule);
            CornerMarks(questChrome,qs,0,0,Amber);
            Glyph(questChrome,Insignia.Tasks,13,9,26,Amber);
            ScreenTextAt(questChrome,"Objectives heading","\u0422\u0435\u043a\u0443\u0449\u0438\u0435 \u0446\u0435\u043b\u0438",48,6,qs.x-62,33,16,false,White);
            Line(questChrome,"Quest header rule",12,46,qs.x-24,1,Workbench.WorkbenchView.Rule);
            var scrollRoot = MakeRect(quests, "Quest page", qs-new Vector2(20,62), new Vector2(0,-23));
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

        private void LayoutSettings(RectTransform body,Vector2 size)
        {
            if (!settingsPanel) return;
            var rect=(RectTransform)settingsPanel.transform;
            var tray=_settingsCard=MakeRect(body,"Controls",size,Vector2.zero);
            rect.SetParent(tray,false);
            Center(rect,size,Vector2.zero);
            int i=0;
            foreach(var name in new[]{"VolumeSlider","SensitivitySlider"})
            {
                if(rect.Find(name) is not RectTransform slider) continue;
                Remember(slider);
                float y=16+i*139;
                var cardSize=new Vector2(size.x-30,126);
                var card=MakeRect(tray,"Control card "+i,cardSize,new Vector2(0,size.y/2-y-63));
                Draw(card,"Card surface",cardSize,Vector2.zero,new Color32(37,44,21,190));
                Border(card,cardSize,0,0,Workbench.WorkbenchView.Rule);
                CornerMarks(card,cardSize,0,0,Amber);
                card.SetAsFirstSibling();
                slider.SetParent(tray,false);
                Glyph(tray,i==0?Insignia.Audio:Insignia.Target,35,y+9,33,Amber);
                ScreenTextAt(tray,name,i==0?"\u0413\u0440\u043e\u043c\u043a\u043e\u0441\u0442\u044c":"\u0427\u0443\u0432\u0441\u0442\u0432\u0438\u0442\u0435\u043b\u044c\u043d\u043e\u0441\u0442\u044c",78,y+7,size.x-230,41,17,false,White);
                HideWhileMounted(slider.Find("Label"));
                Center(slider,new Vector2(size.x-96,35),new Vector2(0,size.y/2-y-74));
                for (int tick=0;tick<=10;tick++)
                {
                    float x=48+(size.x-96)*tick/10;
                    Line(tray,"Scale tick",x,y+98,1,tick%5==0?12:6,Dim);
                }
                var value=ScreenTextAt(tray,"Value","",size.x-155,y+9,120,36,16,false,Amber,TextAnchor.MiddleRight);
                var readout=value.gameObject.AddComponent<TabletSliderReadout>();
                readout.Bind(slider.GetComponent<Slider>(),value,i==0);
                foreach(var img in slider.GetComponentsInChildren<Image>(true))
                    img.color=img.name=="Fill"?Amber:img.name=="Handle"?White:Ink;
                i++;
            }
            if (rect.Find("MainMenuButton") is RectTransform leave)
            {
                Remember(leave);
                leave.SetParent(tray,false);
                Center(leave,new Vector2(289,63),new Vector2(0,54-size.y/2));
                var buttonFrame=MakeRect(leave,"Exit frame",new Vector2(289,63),Vector2.zero);
                _panelDecor.Add(buttonFrame);
                Border(buttonFrame,new Vector2(289,63),0,0,Workbench.WorkbenchView.Rule);
                CornerMarks(buttonFrame,new Vector2(289,63),0,0,Amber);
                Skin(leave.GetComponent<Button>(),Workbench.WorkbenchView.Slate);
                var t=leave.GetComponentInChildren<TMP_Text>(true);
                if (t) { Caption(t,16,White); t.text="\u0413\u043b\u0430\u0432\u043d\u043e\u0435 \u043c\u0435\u043d\u044e"; }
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
            foreach(var decor in _panelDecor)
                if(decor) { decor.gameObject.SetActive(false); decor.SetParent(_worldMenu,false); }
            _panelDecor.Clear();
            if (_questScroll) DestroyLayout(_questScroll.gameObject);
            DestroyLayout(_worldMenu.gameObject);
            if (_tabletGrid) DestroyLayout(_tabletGrid);
            if (_tabletGlass) DestroyLayout(_tabletGlass);
            _tabletGrid = _tabletGlass = null;
            _mounts.Clear();
            _hidden.Clear();
            _indicators.Clear();
            _worldMenu = null;
            _displayGroup = null;
            _home = null;
            _settingsCard = null;
            _pageTitle = null;
            _mapSummary = null;
            _mapAvailability = null;
            _mapAvailabilityBar = null;
            _questScroll = null;
        }

        private void UpdateLandscape(PhoneTab tab, bool changed)
        {
            if (_home == null) return;
            _home.gameObject.SetActive(tab == PhoneTab.None);
            if (_mapSummary) _mapSummary.gameObject.SetActive(tab==PhoneTab.Map);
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
    public sealed class TabletSliderReadout : MonoBehaviour
    {
        private Slider _slider;
        private Text _label;
        private bool _percent;
        private float _last=float.NaN;
        public void Bind(Slider slider,Text label,bool percent)
        {
            _slider=slider;_label=label;_percent=percent;Update();
        }

        private void Update()
        {
            if(!_slider || !_label || _last==_slider.value) return;
            _last=_slider.value;
            _label.text=_percent?Mathf.RoundToInt(_slider.normalizedValue*100)+"%":_slider.value.ToString("0.00");
        }
    }
}

