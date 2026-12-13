using UnityEngine;

namespace _Project.Develop.Runtime.Rendering
{
    [ExecuteAlways]
    public sealed class ForgeStationDetails : MonoBehaviour
    {
        public RemnantGraphicStyleFeature style;
        public GameObject details;

        void Update()
        {
            if (!details || !style) return;
            bool show = style.isActive && style.settings.forgeSurface != null;
            if (details.activeSelf != show) details.SetActive(show);
        }
    }
}