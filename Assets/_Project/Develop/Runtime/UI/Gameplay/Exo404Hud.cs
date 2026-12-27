using UnityEngine;
using UnityEngine.UI;

namespace _Project.Develop.Runtime.UI.Gameplay
{
    // Visual-only overlay: all values are supplied by the existing presenters.
    [DisallowMultipleComponent]
    public sealed class Exo404Hud : MonoBehaviour
    {
        private RectTransform _left,_right;
        private CanvasGroup _group;
        private Text _hpText,_staminaText,_mag,_reserve,_code,_name,_status;
        private readonly Image[] _hp=new Image[12],_st=new Image[12],_ammoSegments=new Image[7];
        private readonly Text[] _counts=new Text[3],_supplyNames=new Text[3],_keys=new Text[3];
        private readonly Image[] _active=new Image[3];
        private readonly RawImage[] _icons=new RawImage[3];
        private readonly int[] _quantity=new int[3];
        private Exo404ArcGraphic _damageArc;
        private bool _supplyInitialized,_tracked,_arsenal;
        private float _health=1,_stamina=1,_drawHealth=1,_drawStamina=1,_damage,_lastUse;
        private int _selected=-1,_currentAmmo,_maxAmmo;
        private Vector3 _lastAngles;
        private Vector2 _inertia;
        private bool _isReloading, _tablet;
        private int _hpLast=-1, _stLast=-1;
        public void SetTablet(bool open) => _tablet=open;
        private Vector2 _leftBase=new Vector2(46,74),_rightBase=new Vector2(-48,72);
        public static Exo404Hud Create(Transform parent)
        {
            var r=Exo404Theme.Rect("EXO-404 V4 (runtime)",parent,Vector2.zero,Vector2.zero,Vector2.zero,Vector2.zero);
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
            var v=r.gameObject.AddComponent<Exo404Hud>();
            v.Build();return v;
        }
        private void Build()
        {
            _group=gameObject.AddComponent<CanvasGroup>();_group.interactable=false;_group.blocksRaycasts=false;
            _left=Exo404Theme.Rect("Left visor plane",transform,new Vector2(270,96),_leftBase,Vector2.zero,Vector2.zero);
            _right=Exo404Theme.Rect("Right visor plane",transform,new Vector2(340,174),_rightBase,new Vector2(1,0),new Vector2(1,0));
            _left.localScale=new Vector3(1.859f,1.716f,1f);
            _right.localScale=new Vector3(1.768f,1.677f,1f);
            var w=Exo404Theme.White;var d=Exo404Theme.Dim;
            Exo404Theme.Icon(_left,"Cross",3,16,24,24,w,_left,1);
            Exo404Theme.Icon(_left,"Stamina",3,58,24,24,w,_left,1);
            Exo404Theme.TextAt(_left,"Health label","\u0417\u0414\u041e\u0420\u041e\u0412\u042c\u0415",37,0,167,20,16,false,d,TextAnchor.MiddleLeft,_left,1);
            Exo404Theme.TextAt(_left,"Stamina label","\u0412\u042b\u041d\u041e\u0421\u041b\u0418\u0412\u041e\u0421\u0422\u042c",37,42,167,20,16,false,d,TextAnchor.MiddleLeft,_left,1);
            _hpText=Exo404Theme.TextAt(_left,"Health percent","100",221,6,40,34,32,true,w,TextAnchor.MiddleRight,_left,1);
            _staminaText=Exo404Theme.TextAt(_left,"Stamina percent","100",221,48,40,34,32,true,w,TextAnchor.MiddleRight,_left,1);
            for(int i=0;i<12;i++)
            {
                _hp[i]=Exo404Theme.Line(_left,"Health segment "+i,37+i*15,23,12,6,w,_left,1);
                _st[i]=Exo404Theme.Line(_left,"Stamina segment "+i,37+i*15,65,12,6,Exo404Theme.Amber,_left,1);
            }
            _code=Exo404Theme.TextAt(_right,"Weapon index","",115,5,111,21,17,false,d,TextAnchor.MiddleCenter,_right,-1);
            _mag=Exo404Theme.TextAt(_right,"Magazine","0",111,21,121,86,86,true,w,TextAnchor.MiddleCenter,_right,-1);
            _reserve=Exo404Theme.TextAt(_right,"Reserve","0",119,105,107,30,34,true,d,TextAnchor.MiddleCenter,_right,-1);
            _name=Exo404Theme.TextAt(_right,"Weapon designation","",103,147,137,19,16,false,Exo404Theme.Amber,TextAnchor.MiddleCenter,_right,-1);
            _name.resizeTextForBestFit=true;_name.resizeTextMinSize=10;_name.resizeTextMaxSize=16;
            Exo404Theme.Icon(_right,"Ammo",108,43,14,32,w,_right,-1);
            for(int i=0;i<7;i++)
                _ammoSegments[i]=Exo404Theme.Line(_right,"Magazine segment "+i,129+i*12,140,9,3,w,_right,-1);
            _status=Exo404Theme.TextAt(_right,"Reload message","",101,165,141,19,15,false,Exo404Theme.Amber,TextAnchor.MiddleCenter,_right,-1);
            MakeSupply(0,0,20,"Injector","\u0418\u043d\u044a\u0435\u043a\u0442\u043e\u0440");
            MakeSupply(1,0,91,"Stim","\u0421\u0442\u0438\u043c\u0443\u043b\u044f\u0442\u043e\u0440");
            MakeSupply(2,254,64,"EMP","\u042d\u041c\u0418");
            var drect=Exo404Theme.Rect("Health impact",transform,new Vector2(82,82),Vector2.zero,new Vector2(.5f,.5f),new Vector2(.5f,.5f));
            _damageArc=drect.gameObject.AddComponent<Exo404ArcGraphic>();_damageArc.SetDamage(0);_damageArc.enabled=false;
            RefreshVitals();RefreshAmmo();RefreshSupplies();
        }
        private void MakeSupply(int i,float x,float y,string icon,string label)
        {
            var w=Exo404Theme.White;
            _keys[i]=Exo404Theme.TextAt(_right,"Quick key "+(i+1),(i+1).ToString(),x,y+5,16,23,19,true,Exo404Theme.Dim,TextAnchor.MiddleCenter,_right,-1);
            _icons[i]=Exo404Theme.Icon(_right,icon,x+14,y-2,36,36,i==2?Exo404Theme.Amber:w,_right,-1);
            _counts[i]=Exo404Theme.TextAt(_right,"Supply count "+(i+1),"0",x+50,y+2,37,29,28,true,w,TextAnchor.MiddleLeft,_right,-1);
            _supplyNames[i]=Exo404Theme.TextAt(_right,label,label,x-7,y+34,102,19,14,false,Exo404Theme.Dim,TextAnchor.MiddleCenter,_right,-1);
            _active[i]=Exo404Theme.Line(_right,"Recent use "+i,x+22,y+54,37,2,Exo404Theme.Amber,_right,-1);
        }
        public void SetHealth(float value) { _health=Mathf.Clamp01(value);if(_health<=0)_drawHealth=0;RefreshVitals(); }
        public void SetStamina(float value) { _stamina=Mathf.Clamp01(value);RefreshVitals(); }
        public void SetAmmo(int magazine,int reserve,int capacity)
        {
            _currentAmmo=Mathf.Max(0,magazine);_maxAmmo=Mathf.Max(1,capacity>0?capacity:Mathf.Max(_maxAmmo,magazine));_mag.text=_currentAmmo.ToString();_reserve.text=Mathf.Max(0,reserve).ToString();RefreshAmmo();
        }
        public void SetWeaponName(string name)
        {
            name=name??string.Empty;int index=name.IndexOf(' ');
            if (index>0 && name.IndexOf('\u00ab')>=0)
            {
                _code.text=name.Substring(0,index);_name.text=name.Substring(index+1).Trim('\u00ab','\u00bb',' ','"').ToUpperInvariant();
            }
            else{_code.text=string.Empty;_name.text=name.ToUpperInvariant();}
        }
        public void SetSupplies(int med,int stim,int emp)
        {
            int[] next={Mathf.Max(0,med),Mathf.Max(0,stim),Mathf.Max(0,emp)};
            for(int i=0;i<3;i++){if(_supplyInitialized && next[i]<_quantity[i]){_selected=i;_lastUse=.6f;}_quantity[i]=next[i];}
            _supplyInitialized=true;RefreshSupplies();
        }
        public void PulseHealth(){_damage=.48f;}
        public void SetArsenal(bool open){_arsenal=open;}
        public void Tick(Camera camera,bool reloading)
        {
            if (_group==null)return;
            float dt=Mathf.Min(.05f,Time.unscaledDeltaTime);
            _drawHealth=Mathf.Lerp(_drawHealth,_health,1-Mathf.Exp(-dt*20));
            _drawStamina=Mathf.Lerp(_drawStamina,_stamina,1-Mathf.Exp(-dt*19));
            _group.alpha=Mathf.Lerp(_group.alpha,_tablet ? 0f : _arsenal ? .23f : 1f,1-Mathf.Exp(-dt*16));
            Vector2 target=Vector2.zero;
            if(camera)
            {
                var angle=camera.transform.eulerAngles;
                if(_tracked&&!_arsenal)
                    target=new Vector2(Mathf.Clamp(Mathf.DeltaAngle(_lastAngles.y,angle.y)*-4f,-8,8),Mathf.Clamp(Mathf.DeltaAngle(_lastAngles.x,angle.x)*4,-6,6));
                _lastAngles=angle;_tracked=true;
            }
            else _tracked=false;
            _inertia=Vector2.Lerp(_inertia,target,1-Mathf.Exp(-dt*14));
            _left.anchoredPosition=_leftBase+_inertia;_right.anchoredPosition=_rightBase+_inertia;
            _damage=Mathf.Max(0,_damage-dt);_damageArc.enabled=_damage>0;
            if(_damage>0)_damageArc.SetDamage(_damage/.48f);
            _lastUse=Mathf.Max(0,_lastUse-dt);
            if(_lastUse<=0&&_selected>=0){_selected=-1;RefreshSupplies();}
            _isReloading=reloading;RefreshVitals();RefreshAmmo();
        }
        private void RefreshVitals()
        {
            if(!_hpText)return;
            int hp=Mathf.RoundToInt(_health*100), st=Mathf.RoundToInt(_stamina*100);
            if (_hpLast!=hp) { _hpText.text=hp.ToString(); _hpLast=hp; }
            if (_stLast!=st) { _staminaText.text=st.ToString(); _stLast=st; }
            Color health=_health<=.35f?Exo404Theme.Red:Exo404Theme.White;
            if(_damage>0)health=Color.Lerp(health,Exo404Theme.Red,_damage/.48f*.55f);
            _hpText.color=health;_staminaText.color=_stamina<=.15f?Exo404Theme.Amber:Exo404Theme.White;
            for(int i=0;i<12;i++)
            {
                var a=health;a.a=Mathf.Lerp(.17f,1,Mathf.Clamp01(_drawHealth*12-i));_hp[i].color=a;
                var b=Exo404Theme.Amber;b.a=Mathf.Lerp(.17f,1,Mathf.Clamp01(_drawStamina*12-i));_st[i].color=b;
            }
        }
        private void RefreshAmmo()
        {
            if(!_mag)return;bool low=_maxAmmo>0&&_currentAmmo<=Mathf.Max(1,Mathf.FloorToInt(_maxAmmo*.2f));
            _mag.color=low?Exo404Theme.Amber:Exo404Theme.White;
            _status.text=_isReloading?"\u041f\u0415\u0420\u0415\u0417\u0410\u0420\u042f\u0414\u041a\u0410":low&&_currentAmmo==0?"\u041c\u0410\u0413\u0410\u0417\u0418\u041d \u041f\u0423\u0421\u0422":low?"\u041c\u0410\u041b\u041e \u041f\u0410\u0422\u0420\u041e\u041d\u041e\u0412":string.Empty;
            float fraction=_maxAmmo>0?(float)_currentAmmo/_maxAmmo:0;
            for(int i=0;i<_ammoSegments.Length;i++){var c=i==6||low?Exo404Theme.Amber:Exo404Theme.Dim;c.a=(i<fraction*7)?1f:.22f;_ammoSegments[i].color=c;}
        }
        private void RefreshSupplies()
        {
            for(int i=0;i<3;i++)
            {
                bool recent=i==_selected&&_lastUse>0;bool empty=_quantity[i]==0;
                _counts[i].text=_quantity[i].ToString();
                Color color=recent?Exo404Theme.Amber:Exo404Theme.White;if(empty)color.a=.35f;
                _counts[i].color=color;_keys[i].color=recent?Exo404Theme.Amber:Exo404Theme.Dim;
                var iconColor=i==2?Exo404Theme.Amber:Exo404Theme.White;if(empty)iconColor.a=.35f;_icons[i].color=iconColor;
                _supplyNames[i].color=recent?Exo404Theme.Amber:Exo404Theme.Dim;_active[i].enabled=recent;
            }
        }
    }
}

