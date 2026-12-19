using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    /// <summary>An active mutation's field body for species without a directional character skin.</summary>
    public sealed class BattleMutationShellView : BattleBoardDnaSprite
    {
        public const string ResourcePath = "Battle/Presentation/Mutation/MutationShell";
        protected override string ArtworkPath => ResourcePath;
        protected override float TintStrength => .6f;
        protected override float LocalSize => 2.25f;

        private MeshRenderer _primitive;
        private bool _ownsVisibility;
        private bool _previousForceOff;

        public void Show(string mutation)
        {
            Bind(mutation);
            if (!ArtworkVisible || _ownsVisibility) return;
            _primitive = GetComponent<MeshRenderer>();
            if (_primitive == null) return;
            _previousForceOff = _primitive.forceRenderingOff;
            // Directional character art separately owns Renderer.enabled. Preserve that state.
            _primitive.forceRenderingOff = true;
            _ownsVisibility = true;
        }

        public void Hide()
        {
            HideImage();
            if (_ownsVisibility && _primitive != null)
                _primitive.forceRenderingOff = _previousForceOff;
            _ownsVisibility = false;
        }

        private void OnDisable() => Hide();
        private void OnDestroy() => Hide();
    }
}
