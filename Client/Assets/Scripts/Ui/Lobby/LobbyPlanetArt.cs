using MyDefense.Battle.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace MyDefense.Lobby
{
    // Private material: changing a selection must never modify another canvas or the source texture.
    // Editor previews also own a transient material and need the same destruction callback.
    [ExecuteAlways, RequireComponent(typeof(RawImage), typeof(MidnightArtworkCrop)), DisallowMultipleComponent]
    public sealed class LobbyPlanetArt : MonoBehaviour
    {
        static readonly int Planet = Shader.PropertyToID("_Planet");
        static readonly int Pulse = Shader.PropertyToID("_Pulse");
        Material surface;
        Image[] stops;
        Image record;
        int selected = -1;
        float remaining, duration;
        bool accessible;

        public void Initialize(RectTransform parent, RectTransform plate)
        {
            if (stops != null) return;
            var image = GetComponent<RawImage>();
            var shader = Resources.Load<Shader>("Lobby/Midnight/PlanetWindow");
            if (image.texture && shader && shader.isSupported)
            {
                surface = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                image.material = surface;
            }
            else Debug.LogWarning("Planet window unavailable; using the observatory backdrop.");
            stops = new Image[PlanetContentCatalog.CanonicalMapIds.Count];
            for (int i = 0; i < stops.Length; i++)
            {
                var rect = LobbyFinalPresentation.Child(parent, "OrbitStop" + i);
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .654f);
                rect.anchoredPosition = new Vector2((i - (stops.Length - 1) * .5f) * 24, 0);
                rect.sizeDelta = new Vector2(10, 6);
                stops[i] = LobbyFinalPresentation.Get<Image>(rect.gameObject);
                stops[i].raycastTarget = false;
                stops[i].color = new Color(.57f,.71f,.91f,.4f);
            }
            var line = LobbyFinalPresentation.Child(plate, "WaveRecord");
            ShopCatalogView.Stretch(line, 0, 0, 1, .045f);
            record = LobbyFinalPresentation.Get<Image>(line.gameObject);
            record.raycastTarget = false;
            record.color = new Color(.31f,.93f,1,.8f);
            record.enabled = false;
        }

        public void Fit(Vector2 body)
        {
            // Retain the entire globe above the planet name on shorter phones.
            if (body.x <= 0 || body.y <= 0) return;
            var rect = (RectTransform)transform;
            float half = Mathf.Min(.46f, .465f * .69f * body.y / body.x);
            ShopCatalogView.Stretch(rect, .5f-half, .31f, .5f+half, 1);
            var crop = GetComponent<MidnightArtworkCrop>();
            crop.focalPoint = new Vector2(.5f,.54f);
            crop.Refresh();
            var uv = GetComponent<RawImage>().uvRect;
            if (surface) surface.SetVector("_BoundsUV", new Vector4(uv.x,uv.y,uv.width,uv.height));
        }

        public void Select(string mapId, bool unlocked, int bestWave, int maxWave)
        {
            if (stops == null) return;
            var ids = PlanetContentCatalog.CanonicalMapIds;
            int index = 0;
            while (index < ids.Count && ids[index] != mapId) index++;
            if (index == ids.Count) return;
            accessible = unlocked;
            record.enabled = unlocked && bestWave > 0 && maxWave > 0;
            if (record.enabled)
                record.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((float)bestWave / maxWave), .045f);
            if (index != selected)
            {
                if (surface) surface.SetFloat(Planet, index);
                if (selected >= 0) Animate(.38f);
                selected = index;
            }
            for (int i = 0; i < stops.Length; i++)
            {
                stops[i].color = i == index ? (unlocked ? new Color(.31f,.93f,1) : Color.white)
                    : new Color(.57f,.71f,.91f,.4f);
                stops[i].rectTransform.sizeDelta = new Vector2(i == index ? 22 : 10, 6);
            }
        }

        public void Reveal()
        {
            if (accessible) Animate(1.55f);
        }

        void Animate(float seconds)
        {
            remaining = duration = seconds;
            if (surface) surface.SetFloat(Pulse, 0);
        }

        void Update()
        {
            if (!surface || remaining <= 0) return;
            remaining = Mathf.Max(0, remaining - Time.unscaledDeltaTime);
            float t = remaining / duration;
            surface.SetFloat(Pulse, 4 * t * (1 - t) * (duration > 1 ? 1 : .17f));
        }

        void OnDestroy()
        {
            if (!surface) return;
            if (TryGetComponent<RawImage>(out var image) && image.material == surface)
                image.material = null;
            if (Application.isPlaying) Destroy(surface);
            else DestroyImmediate(surface);
        }
    }
}
