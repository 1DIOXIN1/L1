using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Impact
{
    public sealed class BulletTracer : MonoBehaviour
    {
        [SerializeField] private LineRenderer line;

        public void Show(float width, float endWidthRatio, Color color)
        {
            line.startWidth = width;
            line.endWidth = width * endWidthRatio;
            line.startColor = color;
            line.endColor = color;
            line.enabled = true;
            gameObject.SetActive(true);
        }

        private bool _profiled;
        private int _originalOrder;

        internal void ShowGuard(float width, MaterialPropertyBlock profile)
        {
            _profiled = true;
            _originalOrder = line.sortingOrder;
            line.sortingOrder = 0;
            line.SetPropertyBlock(profile);
            Show(width * .32f, 3.125f, Color.white);
        }

        internal void ShowShot(MaterialPropertyBlock profile)
        {
            _profiled = true;
            _originalOrder = line.sortingOrder;
            line.sortingOrder = 0;
            line.SetPropertyBlock(profile);
            Show(.001f, 1f, Color.white);
        }

        internal void ShapeShot(float width, float opacity)
        {
            line.startWidth = width * .38f;
            line.endWidth = width;
            line.startColor = line.endColor = new Color(1f, 1f, 1f, opacity);
        }

        public void SetEndpoints(Vector3 start, Vector3 end)
        {
            line.SetPosition(0, start);
            line.SetPosition(1, end);
        }

        public void Hide()
        {
            if (_profiled)
            {
                line.SetPropertyBlock(null);
                line.sortingOrder = _originalOrder;
                _profiled = false;
            }
            line.enabled = false;
            gameObject.SetActive(false);
        }

        private void Awake()
        {
            line.enabled = false;
            gameObject.SetActive(false);
        }
    }
}
