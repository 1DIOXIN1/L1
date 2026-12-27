using UnityEngine;
using _Project.Develop.Runtime.UI.Core;

namespace _Project.Develop.Runtime.UI.Gameplay.Interaction
{
    public sealed class InteractionHintView : MonoBehaviour, IView
    {
        public void SetVisible(bool visible) => gameObject.SetActive(visible);
    }
}
