using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType;

namespace _Project.Develop.Runtime.UI.Gameplay
{
    // One 8 x 4 white-alpha sheet. All screens use the same symbols, tints and hit states.
    internal enum Insignia
    {
        Health, Charge, Injector, Stim, EMP, Cartridges, Map, Tasks,
        Sliders, Signal, Crest, Forge, Metal, Magazine, Suppressor, Sight,
        Grip, Stock, Home, School, Yard, Check, Lock, Target,
        Door, Vent, Hand, Archive, Return, Box, Arrow, Audio
    }

    internal static class Exo404Theme
    {
        internal static readonly Color White = new Color(.96f,.96f,.91f,1);
        internal static readonly Color Dim = new Color(.78f,.80f,.76f,.9f);
        internal static readonly Color Amber = new Color(1f,.77f,.29f,1);
        internal static readonly Color Red = new Color(1f,.34f,.23f,1);
        internal static readonly Color Ink = new Color32(13,15,16,255);
        internal static readonly Color Surface = new Color32(34,36,35,255);
        internal static readonly Color Divider = new Color32(188,190,177,102);
        internal static readonly Color Ready = new Color32(241,234,201,255);
        internal static readonly Color Glass = new Color32(8,15,20,156);
        internal static Color Alpha(Color c,float a) { c.a=a; return c; }

        private static Font _digits, _label;
        private static readonly Dictionary<string, Texture2D> Textures = new();
        private static readonly Dictionary<string, Sprite> Sprites = new();
        private static readonly Sprite[] Symbols = new Sprite[32];
        private static Sprite _plate;
        internal static Font Digits => _digits != null ? _digits : (_digits = Resources.Load<Font>("EXO404/BarlowCondensed-Regular"));
        internal static Font Label => _label != null ? _label : (_label = Resources.Load<Font>("EXO404/Manrope-Regular"));
        internal static Font Fallback => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        internal static Texture2D Texture(string name)
        {
            if (!Textures.TryGetValue(name,out var t) || t == null)
                Textures[name] = t = Resources.Load<Texture2D>("EXO404/"+name);
            return t;
        }

        internal static Sprite Symbol(Insignia symbol)
        {
            int id = (int)symbol;
            if (Symbols[id]) return Symbols[id];
            Texture2D atlas = Texture("Insignia");
            int width = atlas.width / 8;
            var rect = new Rect(id % 8 * width, (3 - id / 8) * width, width, width);
            Sprite sprite = Sprite.Create(atlas, rect, Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect);
            sprite.name = symbol.ToString();
            return Symbols[id] = sprite;
        }

        internal static Sprite Plate
        {
            get
            {
                if (_plate) return _plate;
                var t = Texture("Corner");
                _plate = Sprite.Create(t, new Rect(0,0,t.width,t.height), Vector2.one * .5f, 100, 0,
                    SpriteMeshType.FullRect, new Vector4(12,12,12,12));
                return _plate;
            }
        }

        internal static void Cut(Image background, Color color)
        {
            background.sprite = Plate;
            background.type = Image.Type.Sliced;
            background.color = color;
        }

        internal static void ButtonTone(Button button, Color idle, Color hover, Color disabled)
        {
            button.transition = Selectable.Transition.ColorTint;
            button.navigation = new Navigation {mode=Navigation.Mode.None};
            var block = button.colors;
            block.normalColor = idle;
            block.highlightedColor = hover;
            block.pressedColor = new Color32(166,99,29,255);
            block.disabledColor = disabled;
            block.selectedColor = idle;
            block.colorMultiplier = 1;
            block.fadeDuration = .075f;
            button.colors = block;
        }

        internal static Image Glyph(Transform parent, Insignia symbol, float x, float y, float side, Color color,
            RectTransform plane=null, int facing=0)
        {
            var im = Line(parent,symbol.ToString(),x,y,side,side,color,plane,facing);
            im.sprite = Symbol(symbol);
            im.preserveAspect = true;
            return im;
        }

        internal static Image PlateAt(Transform parent, string name, float x, float y, float w, float h,
            Color color, RectTransform plane=null, int facing=0)
        {
            var image = Line(parent,name,x,y,w,h,color,plane,facing);
            Cut(image,color);
            return image;
        }

        internal static void Fit(Text label,int size,Color c,TextAnchor anchor=TextAnchor.MiddleLeft)
        {
            label.font = Label ?? Fallback;
            label.fontStyle = FontStyle.Normal;
            label.fontSize = size;
            label.color = c;
            label.alignment = anchor;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMaxSize = size;
            label.resizeTextMinSize = Mathf.Max(11, size - 7);
            label.raycastTarget = false;
        }
        
        internal static Sprite WeaponIcon(WeaponType type, Sprite fallback)
        {
            string key = type switch { WeaponType.Ak74 => "Rezon", WeaponType.Usp => "Iskra", WeaponType.Shotgun => "Prolom", _ => null };
            if (key == null) return fallback;
            if (Sprites.TryGetValue(key,out var icon) && icon != null) return icon;
            var t=Texture(key);
            if (!t) return fallback;
            icon=Sprite.Create(t,new Rect(0,0,t.width,t.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
            icon.name="EXO404_"+key; Sprites[key]=icon; return icon;
        }
        internal static RectTransform Rect(string name, Transform parent, Vector2 size, Vector2 position, Vector2 anchor, Vector2 pivot)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            r.gameObject.layer=parent.gameObject.layer;
            r.SetParent(parent,false);r.anchorMin=r.anchorMax=anchor;r.pivot=pivot;r.sizeDelta=size;r.anchoredPosition=position; return r;
        }
        internal static RectTransform Top(string name,Transform parent,float x,float y,float w,float h)
            => Rect(name,parent,new Vector2(w,h),new Vector2(x,-y),new Vector2(0,1),new Vector2(0,1));
        internal static void Project(Graphic g,RectTransform plane,int side)
        {
            if (!g || !plane || side==0) return;
            var e=g.gameObject.AddComponent<Exo404Projection>();
            e.Configure(plane,side);
        }
        internal static Text TextAt(Transform parent, string name, string text, float x,float y,float w,float h,
            int size,bool digits,Color color,TextAnchor alignment=TextAnchor.MiddleLeft,RectTransform plane=null,int side=0)
        {
            var r=Top(name,parent,x,y,w,h);
            var t=r.gameObject.AddComponent<Text>();
            t.font=(digits?Digits:Label) ?? Label ?? Fallback;
            t.fontSize=size;t.alignment=alignment;t.color=color;t.supportRichText=false;
            t.horizontalOverflow=HorizontalWrapMode.Overflow;t.verticalOverflow=VerticalWrapMode.Overflow;
            t.raycastTarget=false;t.text=text;
            if(plane) {
                var shadow = r.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0,0,0,.68f);
                shadow.effectDistance = new Vector2(.8f,-1.2f);
            }
            Project(t,plane,side);
            return t;
        }
        internal static RawImage Icon(Transform parent,string key,float x,float y,float w,float h,Color color,RectTransform plane=null,int side=0)
        {
            var r=Top(key,parent,x,y,w,h);var im=r.gameObject.AddComponent<RawImage>();im.texture=Texture(key);im.color=color;im.raycastTarget=false;im.enabled=im.texture!=null;Project(im,plane,side);return im;
        }
        internal static Image Line(Transform parent,string name,float x,float y,float w,float h,Color color,RectTransform plane=null,int side=0)
        {
            var r=Top(name,parent,x,y,w,h);var image=r.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;Project(image,plane,side);return image;
        }
        }
}

