using UnityEngine;
using UnityEngine.UI;

namespace _Project.Develop.Runtime.UI.Gameplay
{
    // Project every UI vertex into one of two mirrored visor planes.
    // The source graphics and their gameplay data are untouched.
    [DisallowMultipleComponent]
    public sealed class Exo404Projection : BaseMeshEffect
    {
        [SerializeField] private RectTransform plane;
        [SerializeField] private int direction=1;
        public void Configure(RectTransform owner,int side) { plane=owner;direction=side;graphic.SetVerticesDirty(); }
        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || plane==null || vh.currentVertCount==0) return;
            var local=(RectTransform)transform;
            var toPlane=plane.worldToLocalMatrix*local.localToWorldMatrix;
            var fromPlane=local.worldToLocalMatrix*plane.localToWorldMatrix;
            Vector2 center=plane.rect.center;
            float sin=Mathf.Sin(29f*Mathf.Deg2Rad)*direction;
            float cos=Mathf.Cos(29f*Mathf.Deg2Rad);
            UIVertex v=default;
            for(int i=0;i<vh.currentVertCount;i++)
            {
                vh.PopulateUIVertex(ref v,i);
                Vector3 p=toPlane.MultiplyPoint3x4(v.position);
                float x=p.x-center.x,y=p.y-center.y;
                float z=-x*sin, scale=1050f/(1050f-z);
                // Optical center is above both instrument modules.
                p.x=center.x+x*cos*scale;
                p.y=center.y+(y-290f)*scale+290f;
                v.position=fromPlane.MultiplyPoint3x4(p);
                vh.SetUIVertex(v,i);
            }
        }
    }
}

