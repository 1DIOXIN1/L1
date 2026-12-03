using _Project.Develop.Runtime.UI.Core;
using UnityEngine;
using UnityEngine.UI;

namespace _Project.Develop.Runtime.UI.Gameplay.Interaction
{
    public sealed class InteractionHintView : MonoBehaviour, IView
    {
        [SerializeField] private Canvas canvas;
        [SerializeField] private Image iconImage;
        [SerializeField] private CanvasGroup canvasGroup;

        [SerializeField] private RectTransform worldMarker;
        private Camera _worldCamera;

        public void SetCamera(Camera worldCamera)
        {
            _worldCamera = worldCamera;
            if (canvas != null)
                canvas.worldCamera = worldCamera;
        }

        public void SetVisible(bool visible)
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = visible ? 1f : 0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
                return;
            }

            gameObject.SetActive(visible);
        }

        public void SetWorldPose(Vector3 position, Quaternion rotation)
        {
            if (worldMarker != null && canvas != null && _worldCamera != null)
            {
                Vector3 screenPoint = _worldCamera.WorldToScreenPoint(position);
                Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                        (RectTransform)canvas.transform, screenPoint, uiCamera, out Vector2 localPoint))
                    worldMarker.anchoredPosition = localPoint;
                return;
            }

            transform.SetPositionAndRotation(position, rotation);
        }

        public void SetIcon(Sprite sprite)
        {
            if (iconImage == null)
                return;

            iconImage.sprite = sprite;
            iconImage.enabled = sprite != null;
        }
    }
}
