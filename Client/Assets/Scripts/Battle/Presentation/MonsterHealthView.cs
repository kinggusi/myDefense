using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace MyDefense.Battle
{
    [DefaultExecutionOrder(1700)]
    public class MonsterHealthView : MonoBehaviour
    {
        [SerializeField] private MonsterStat _monsterStat;
        [SerializeField] private Renderer _monsterRenderer;
        [SerializeField] private RectTransform _healthCanvasRoot;
        [SerializeField] private TMP_Text _hpText;
        [SerializeField] private Slider _hpSlider;
        [SerializeField] private float _worldYOffset = 0.25f;

        private Vector3 _initialMonsterLossyScale = Vector3.one;
        private Vector3 _initialCanvasLocalScale = Vector3.one;
        private bool _presentationDead;
        private bool _compact;
        private bool _restoreLabel;
        private int _lastHpInt=int.MinValue,_lastMaxInt=int.MinValue;
        public int TextRefreshCount {get;private set;}
        private float _artTop;
        internal Vector2 SharedTrackOffset { get; set; }
        public Renderer SetPresentationRenderer(Renderer renderer, float artTop = 0f)
        {
            SetCompact(false);
            Renderer previous = _monsterRenderer;
            _monsterRenderer = renderer;
            _artTop = artTop;
            SharedTrackOffset = default;
            return previous;
        }
        public void SetPresentationDead(bool dead)
        {
            if (_presentationDead == dead) return;
            _presentationDead = dead;
            ApplyVisibility();
        }

        private void ApplyVisibility()
        {
            bool visible = !_presentationDead && (!_compact || _monsterStat == null ||
                           (_monsterStat.CurrentHp > 0f && _monsterStat.CurrentHp < _monsterStat.MaxHp));
            if (_healthCanvasRoot != null && _healthCanvasRoot.gameObject.activeSelf != visible)
                _healthCanvasRoot.gameObject.SetActive(visible);
        }

        internal void SetCompact(bool compact)
        {
            // A text-only legacy view has no bar to fall back to.
            compact &= _hpSlider != null && _monsterStat != null;
            if (_compact == compact) return;
            _compact = compact;
            if (compact)
            {
                _restoreLabel = _hpText != null && _hpText.enabled;
                if (_restoreLabel) _hpText.enabled = false;
            }
            else
            {
                if (_restoreLabel && _hpText != null) _hpText.enabled = true;
                _restoreLabel = false;
                if (_monsterStat != null) UpdateHpUI(_monsterStat.CurrentHp, _monsterStat.MaxHp);
            }
            ApplyVisibility();
        }

        private void Awake()
        {
            if (_monsterStat == null) _monsterStat = GetComponentInParent<MonsterStat>();
            if (_monsterStat != null) _initialMonsterLossyScale = _monsterStat.transform.lossyScale;
            if (_healthCanvasRoot != null) _initialCanvasLocalScale = _healthCanvasRoot.localScale;
            BindWidgets();
        }

        // A legacy prefab may have just a label, just a slider, or neither. Rebind
        // when its children change rather than searching for missing controls each frame.
        private void OnTransformChildrenChanged() => BindWidgets();

        private void BindWidgets()
        {
            if (_healthCanvasRoot == null)
            {
                var canvas = GetComponentInChildren<Canvas>(true);
                if (canvas == null) return;
                _healthCanvasRoot = canvas.GetComponent<RectTransform>();
                _initialCanvasLocalScale = _healthCanvasRoot.localScale;
            }
            if (_hpText == null)
            {
                _hpText = GetComponentInChildren<TMP_Text>(true);
                _lastHpInt = _lastMaxInt = int.MinValue;
            }
            if (_hpSlider == null) _hpSlider = GetComponentInChildren<Slider>(true);
            ApplyVisibility();
            if (_monsterStat != null) UpdateHpUI(_monsterStat.CurrentHp, _monsterStat.MaxHp);
        }

        private void OnEnable()
        {
            if (_monsterStat != null)
            {
                _monsterStat.OnHpChanged += UpdateHpUI;
                _monsterStat.OnHpInitialized += UpdateHpUI;
                _presentationDead = _monsterStat.IsDead;
            }
            BindWidgets();
        }

        private void OnDisable()
        {
            if (_monsterStat == null) return;
            _monsterStat.OnHpChanged -= UpdateHpUI;
            _monsterStat.OnHpInitialized -= UpdateHpUI;
        }

        private void LateUpdate()
        {
            if (_healthCanvasRoot == null) BindWidgets();
            if (_presentationDead || _healthCanvasRoot == null || !_healthCanvasRoot.gameObject.activeSelf) return;
            if (_monsterRenderer == null)
            {
                _monsterRenderer = _monsterStat == null ? GetComponent<Renderer>() : _monsterStat.GetComponent<Renderer>();
                _artTop = 0f;
                if (_monsterRenderer == null) return;
            }
            AlignCanvas(Camera.main);
        }

        private void AlignCanvas(Camera camera)
        {
            Vector3 position;
            if (_artTop > 0f)
            {
                // Culling bounds include transparent margins. The authored top follows
                // the billboard even as the two tracks converge on the shared lane.
                var body = _monsterRenderer.transform;
                position = body.TransformPoint(0f, _artTop, 0f) + body.up * (.115f + SharedTrackOffset.y)
                    + body.right * SharedTrackOffset.x;
            }
            else
            {
                Bounds bounds = _monsterRenderer.bounds;
                position = bounds.center + Vector3.up * (bounds.extents.y + _worldYOffset);
            }
            if (_healthCanvasRoot.position != position) _healthCanvasRoot.position = position;
            if (camera != null)
            {
                Quaternion rotation = camera.transform.rotation;
                if (_healthCanvasRoot.rotation != rotation) _healthCanvasRoot.rotation = rotation;
            }
            if (_monsterStat == null) return;
            Vector3 current = _monsterStat.transform.lossyScale;
            Vector3 initial = _initialMonsterLossyScale;
            if (current.x <= .0001f || current.y <= .0001f || current.z <= .0001f ||
                initial.x <= .0001f || initial.y <= .0001f || initial.z <= .0001f) return;
            Vector3 scale = Vector3.Scale(_initialCanvasLocalScale, new Vector3(
                initial.x / current.x, initial.y / current.y, initial.z / current.z));
            if (_compact) { scale.x *= .48f; scale.y *= .68f; }
            if (_healthCanvasRoot.localScale != scale) _healthCanvasRoot.localScale = scale;
        }

        private void UpdateHpUI(float currentHp, float maxHp)
        {
            int curInt = Mathf.RoundToInt(currentHp);
            int maxInt = Mathf.RoundToInt(maxHp);

            if (_compact) ApplyVisibility();
            if (!_compact && _hpText != null && (_lastHpInt!=curInt||_lastMaxInt!=maxInt))
            {
                _hpText.text = $"{curInt} / {maxInt}";
                _lastHpInt=curInt;_lastMaxInt=maxInt;TextRefreshCount++;
            }

            if (_hpSlider != null)
            {
                if(!Mathf.Approximately(_hpSlider.maxValue,maxHp))_hpSlider.maxValue = maxHp;
                if(!Mathf.Approximately(_hpSlider.value,currentHp))_hpSlider.value = currentHp;
            }
        }
    }
}
