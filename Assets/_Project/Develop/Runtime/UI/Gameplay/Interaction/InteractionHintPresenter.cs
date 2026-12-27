using _Project.Develop.Runtime.Gameplay.Features.Main.Interactables;
using _Project.Develop.Runtime.UI.Core;

namespace _Project.Develop.Runtime.UI.Gameplay.Interaction
{
    public sealed class InteractionHintPresenter : IPresenter
    {
        private readonly InteractionService _interactions;
        private readonly InteractionHintView _view;
        private readonly ViewsFactory _views;

        public InteractionHintPresenter(InteractionService interactions, InteractionHintView view, ViewsFactory views)
        {
            _interactions = interactions;
            _view = view;
            _views = views;
        }

        public void Initialize()
        {
            _interactions.FocusChanged += OnFocusChanged;
            OnFocusChanged(_interactions.CurrentFocus);
        }

        public void Dispose()
        {
            _interactions.FocusChanged -= OnFocusChanged;
            _views.Release(_view);
        }

        private void OnFocusChanged(IInteractable focus) => _view.SetVisible(focus != null);
    }
}
