using System.Collections.Generic;
using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Painted DNA-related board art with a render-only drag copy and shared sprites.</summary>
    public abstract class BattleBoardDnaSprite : MonoBehaviour
    {
        private static readonly Dictionary<string, Sprite> Sprites = new();
        private SpriteRenderer _image;
        private string _mutation;
        private Color _ink;
        protected abstract string ArtworkPath { get; }
        protected abstract float TintStrength { get; }
        protected abstract float LocalSize { get; }
        public bool ArtworkVisible => _image != null && _image.enabled && _image.sprite != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            foreach (Sprite sprite in Sprites.Values) BattleSpriteGeometry.Release(sprite);
            Sprites.Clear();
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void ClearBeforeAssemblyReload()
        {
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= ResetCache;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += ResetCache;
        }
#endif

        public void Bind(string mutationType)
        {
            // Regular art reconciliation must preserve drag dimming and the shared sprite.
            if (ArtworkVisible && _mutation == mutationType) return;
            if (_image == null)
            {
                _image = new GameObject("DNA artwork").AddComponent<SpriteRenderer>();
                _image.transform.SetParent(transform, false);
                _image.transform.localScale = Vector3.one * LocalSize;
                _image.sortingOrder = 3;
            }
            _image.sprite = GetSharedSprite(ArtworkPath);
            _image.enabled = _image.sprite != null;
            _mutation = mutationType;
            Color accent = MutationAuraView.ResolveColor(mutationType);
            _ink = accent.a > 0 ? Color.Lerp(Color.white, accent, TintStrength) : Color.white;
            SetPreviewDim(1f);
            LateUpdate();
        }

        protected void HideImage()
        {
            if (_image != null) _image.enabled = false;
        }

        public bool TryGetBodyBounds(out Bounds bounds)
        {
            bounds = ArtworkVisible ? _image.bounds : default;
            return ArtworkVisible;
        }

        private static Sprite GetSharedSprite(string path)
        {
            if (Sprites.TryGetValue(path, out Sprite cached)) return cached;
            Texture2D texture = Resources.Load<Texture2D>(path);
            if (texture == null)
            {
                Debug.LogWarning("[Battle] Missing DNA artwork at Resources/" + path);
                Sprites[path] = null;
                return null;
            }
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, .5f), Mathf.Max(texture.width, texture.height), 0, SpriteMeshType.FullRect);
            sprite.name = texture.name;
            sprite.hideFlags = HideFlags.DontSave;
            Sprites[path] = sprite;
            return sprite;
        }

        protected void LateUpdate()
        {
            if (ArtworkVisible) _image.transform.rotation = BattleSpriteGeometry.ViewRotation;
        }

        public void SetPreviewDim(float amount)
        {
            if (_image != null)
                _image.color = new Color(_ink.r, _ink.g, _ink.b, Mathf.Clamp01(amount));
        }

        public GameObject CreateDragGhost()
        {
            if (!ArtworkVisible) return null;
            var ghost = new GameObject(_image.sprite.name + " drag preview").AddComponent<SpriteRenderer>();
            ghost.sprite = _image.sprite;
            ghost.color = _ink;
            ghost.sortingOrder = _image.sortingOrder + 1;
            ghost.transform.SetPositionAndRotation(_image.transform.position, _image.transform.rotation);
            ghost.transform.localScale = _image.transform.lossyScale;
            return ghost.gameObject;
        }
    }
}
