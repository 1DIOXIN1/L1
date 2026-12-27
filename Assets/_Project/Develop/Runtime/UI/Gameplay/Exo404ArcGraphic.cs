using UnityEngine;
using UnityEngine.UI;
namespace _Project.Develop.Runtime.UI.Gameplay
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class Exo404ArcGraphic : MaskableGraphic
    {
        private float _span=120,_inner=.42f,_damage;
        private bool _selected,_equipped,_isDamage;
        public void ConfigureSector(float span,float innerRatio)
        {
            _span=span;_inner=innerRatio;_isDamage=false;raycastTarget=false;SetVerticesDirty();
        }
        public void SetSelection(bool active,bool equipped)
        {
            if(_selected==active&&_equipped==equipped)return;
            _selected=active;_equipped=equipped;SetVerticesDirty();
        }
        public void SetDamage(float alpha)
        {
            _isDamage=true;_damage=alpha;raycastTarget=false;SetVerticesDirty();
        }
        static Vector2 P(float r,float angle,Vector2 c)
        {
            float rad=angle*Mathf.Deg2Rad;return c+new Vector2(Mathf.Sin(rad),Mathf.Cos(rad))*r;
        }
        static void Quad(VertexHelper vh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color col)
        {
            int i=vh.currentVertCount; vh.AddVert(a,col,Vector2.zero);vh.AddVert(b,col,Vector2.zero);vh.AddVert(c,col,Vector2.zero);vh.AddVert(d,col,Vector2.zero);vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);
        }
        static void Arc(VertexHelper vh,Vector2 c,float r0,float r1,float a,float b,Color color)
        {
            int steps=Mathf.Max(2,Mathf.CeilToInt(Mathf.Abs(b-a)/3f));
            for(int i=0;i<steps;i++)
            {
                float x=Mathf.Lerp(a,b,i/(float)steps),y=Mathf.Lerp(a,b,(i+1)/(float)steps);
                Quad(vh,P(r0,x,c),P(r1,x,c),P(r1,y,c),P(r0,y,c),color);
            }
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var rect=rectTransform.rect;Vector2 c=rect.center;float r=Mathf.Min(rect.width,rect.height)*.5f;
            if(r<=0)return;
            if(_isDamage)
            {
                var rc=new Color(1f,.21f,.13f,_damage*.85f);
                Arc(vh,c,r-3,r,225,315,rc); Arc(vh,c,r-3,r,45,135,rc);
                return;
            }
            float a=3.5f,b=Mathf.Max(a+.1f,_span-3.5f),inner=r*_inner;
            var fill=_selected?new Color(.72f,.55f,.26f,.13f):new Color(.09f,.12f,.12f,_equipped ? .32f : .22f);
            var edge=_selected?new Color(1,.77f,.29f,.95f):new Color(.92f,.93f,.87f,_equipped ? .65f : .42f);
            Arc(vh,c,inner,r-4,a,b,fill);
            Arc(vh,c,r-3,r,a,b,edge);
            if(_selected)Arc(vh,c,r-8,r-5,a,b,new Color(1f,.77f,.29f,.25f));
            Arc(vh,c,inner,inner+1,a,b,new Color(edge.r,edge.g,edge.b,edge.a*.42f));
            Arc(vh,c,inner,r-4,a,a+.28f,new Color(edge.r,edge.g,edge.b,edge.a*.65f));
            Arc(vh,c,inner,r-4,b-.28f,b,new Color(edge.r,edge.g,edge.b,edge.a*.65f));
        }
    }
}

