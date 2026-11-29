using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Weapon
{
    public sealed class ShockerChargeDisplay : MonoBehaviour
    {
        [SerializeField] private Transform[] bars;
        private Weapon _weapon;
        private Vector3[] _fullScale;
        private Vector3[] _fullPosition;

        private void Awake()
        {
            _fullScale = new Vector3[bars.Length];
            _fullPosition = new Vector3[bars.Length];
            for (int i = 0; i < bars.Length; i++)
            {
                _fullScale[i] = bars[i].localScale;
                _fullPosition[i] = bars[i].localPosition;
            }
        }

        public void Bind(Weapon weapon) => _weapon = weapon;

        private void LateUpdate()
        {
            SetCharge(_weapon?.ChargeNormalized ?? 1f);
        }

        public void SetCharge(float charge)
        {
            for (int i = 0; i < bars.Length; i++)
            {
                float fill = Mathf.Clamp01(charge * 3f - i % 3);
                Vector3 scale = _fullScale[i];
                scale.y *= fill;
                bars[i].localScale = scale;
                Vector3 position = _fullPosition[i];
                position.y -= _fullScale[i].y * (1f - fill) * .5f;
                bars[i].localPosition = position;
            }
        }
    }
}

