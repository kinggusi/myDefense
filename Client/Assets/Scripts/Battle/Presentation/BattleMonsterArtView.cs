using System.Collections.Generic;
using MyDefense.Battle.Runtime;
using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Passive monster artwork, evaluated after the existing local lane remap.</summary>
    [DefaultExecutionOrder(1500)]
    public sealed class BattleMonsterArtView:MonoBehaviour
    {
        private BattleMonsterNetworkState _state;
        private PlanetBattlefieldView _field;
        private MonsterStat _stat;
        private BattlePresentationAtlas _atlas;
        private BattlePlanetFauna _fauna;
        private float _bank, _bankTarget, _lastMotionAt;
        private Renderer _legacy;
        private bool _legacyEnabled;
        private Transform _stage;
        private MeshFilter _filter;
        private MeshRenderer _renderer;
        private SharedPaint _paint;
        private MonsterHealthView _health;
        private Renderer _healthPrevious;
        private readonly Dictionary<int,BattlePresentationFrameCache.Lease> _frames=new();
        private MaterialPropertyBlock _properties;
        private Vector3 _previous;
        private float _height,_distance,_lastHp,_flashUntil,_deathAt=-1,_revealAt=-100;
        private float _lastViewAt;
        private int _direction;
        private bool _boss;
        private bool _upperBoss;
        internal BattleMonsterArtView OtherBody { get; private set; }
        internal int HealthLane { get; set; }
        internal void SetCrowded(bool crowded)
        {
            if (_health != null) _health.SetCompact(crowded && !_boss && _fauna != null);
        }
        internal const float ContactFraction = .52f;
        private float _trigger;
        private bool _mirror,_released=true;
        public Renderer BodyRenderer=>_renderer;
        public float Opacity {get;private set;}=1;
        public int HitFlashCount {get;private set;}
        public bool IsDying=>_deathAt>=0;
        public const float FootHeight=.035f; // Common Battle presentation ground; waypoint/collider heights remain unchanged.

        // All per-monster values, including the atlas, live on the renderer's property block.
        private sealed class SharedPaint
        {
            private static readonly Dictionary<Shader, SharedPaint> Active = new();
            private readonly Shader _shader;
            private int _users;
            public readonly Material Material;

            private SharedPaint(Shader shader)
            {
                _shader = shader;
                Material = new Material(shader);
            }

            public static SharedPaint Acquire(Shader shader)
            {
                if (!Active.TryGetValue(shader, out var paint) || paint.Material == null)
                    Active[shader] = paint = new SharedPaint(shader);
                paint._users++;
                return paint;
            }

            public void Release()
            {
                if (--_users != 0) return;
                if (Active.TryGetValue(_shader, out var current) && current == this)
                    Active.Remove(_shader);
                BattleSpriteGeometry.Release(Material);
            }
        }

        /// <summary>Current local-field socket from fixed artwork geometry, independent of LateUpdate order.</summary>
        public Vector3 ResolveHitPoint(Vector3 presentationRoot)
            =>_released||_renderer==null?presentationRoot:ResolveSocket(presentationRoot,_height,BattleSpriteGeometry.ViewRotation,_field);

        internal static float BodyHeight(string monsterId,float scale)
            =>(monsterId=="ELITE_MONSTER"?1f:.78f)*Mathf.Max(.01f,scale);

        private static Vector3 ArtworkFoot(Vector3 root, Vector3 offset, PlanetBattlefieldView field)
        {
            if (field != null) root = field.ProjectLane(root, offset.z);
            return new Vector3(root.x, FootHeight, root.z);
        }

        internal static Vector3 ResolveSocket(Vector3 root, float height, Quaternion viewRotation, PlanetBattlefieldView field = null)
        {
            Vector3 offset = viewRotation * (Vector3.up * (height * ContactFraction));
            return ArtworkFoot(root, offset, field) + offset;
        }
        public static Vector3 ResolveHitPoint(Transform target,Vector3 presentationRoot)
        {
            var view=target==null?null:target.GetComponent<BattleMonsterArtView>();
            return view==null?presentationRoot:view.ResolveHitPoint(presentationRoot);
        }

        public bool Configure(BattleMonsterArtCatalog catalog,string monsterId,float scale,BattleMonsterNetworkState state=null,
            string mapId=null, float warningThreshold=0f, PlanetBattlefieldView field=null)
        {
            BattlePresentationAtlas atlas=catalog==null?null:catalog.Resolve(monsterId);
            if(atlas==null||!atlas.Available||catalog.Shader==null)return false;
            // Unity native-backed objects cannot be constructed by a MonoBehaviour field initializer.
            _properties??=new MaterialPropertyBlock();
            ReleaseArtwork();_released=false;_state=state;_atlas=atlas;_height=BodyHeight(monsterId,scale);
            _field=field;
            _stat=_upperBoss && state != null ? state.GetComponent<MonsterStat>() : GetComponent<MonsterStat>();
            _lastHp=_stat==null?0:_stat.CurrentHp;
            _boss=monsterId=="WAVE_BOSS";
            _trigger=warningThreshold;
            var tone=BattlePlanetTone.Resolve(mapId);
            _properties.Clear();
            int rank = _boss ? 2 : monsterId=="ELITE_MONSTER" ? 1 : 0;
            _fauna = BattlePlanetFauna.Acquire(tone.Index, rank);
            _bank = _bankTarget = 0f;
            _lastMotionAt = float.NegativeInfinity;
            HitFlashCount = 0;
            _properties.SetVector("_Planet", new Vector4(tone.Index,rank,_fauna!=null?1:0,0));
            _properties.SetColor("_Shell",tone.Shell);
            _properties.SetColor("_Accent",tone.Accent);
            if(_stat!=null){_stat.OnHpChanged+=HealthChanged;_stat.OnHpInitialized+=HealthInitialized;}
            _legacy=GetComponent<Renderer>();if(_legacy!=null){_legacyEnabled=_legacy.enabled;_legacy.enabled=false;}
            _stage=new GameObject("Painted monster body",typeof(MeshFilter),typeof(MeshRenderer)).transform;_stage.SetParent(transform,false);
            _filter=_stage.GetComponent<MeshFilter>();_renderer=_stage.GetComponent<MeshRenderer>();
            _paint = SharedPaint.Acquire(catalog.Shader);
            _renderer.sharedMaterial = _paint.Material;
            if (_fauna != null)
            {
                _filter.sharedMesh = _fauna.Surface;
                _properties.SetVector("_Cell",_fauna.Cell);
                _properties.SetTexture("_MainTex",_fauna.Texture);
            }
            _health=GetComponentInChildren<MonsterHealthView>(true);
            if(_health!=null)_healthPrevious=_health.SetPresentationRenderer(_renderer, _fauna?.Top ?? 0f);
            _previous=transform.position;_distance=0;_direction=0;_mirror=false;_deathAt=-1;_flashUntil=0;_revealAt=-100;_lastViewAt=Time.unscaledTime;Opacity=1;
            if (!_upperBoss && state != null && state.SharedBoss)
            {
                // The upper body is a visual child only. Both bodies observe the same stat,
                // warning and death. There is no second collider, spawn record or health pool.
                var echo = new GameObject("Shared boss upper body");
                echo.transform.SetParent(transform, false);
                OtherBody = echo.AddComponent<BattleMonsterArtView>();
                OtherBody._upperBoss = true;
                if (!OtherBody.Configure(catalog, monsterId, scale, state, mapId, warningThreshold, field))
                {
                    ReleaseArtwork();
                    return false;
                }
            }
            LateUpdate();return true;
        }
        public void RevealLiveSpawn(float age=0){if(!_released&&!IsDying)_revealAt=Time.unscaledTime-Mathf.Clamp(age,0,.12f);}
        private void HealthInitialized(float hp,float max){_lastHp=hp;_flashUntil=0;}
        private void HealthChanged(float hp,float max)
        {
            if(hp<_lastHp-.0001f&&hp>0&&!IsDying){_flashUntil=Time.unscaledTime+.09f;HitFlashCount++;}
            _lastHp=hp;
        }
        private void LateUpdate()
        {
            if(_released||_stage==null)return;
            bool networkReady=_state!=null&&_state.Object!=null&&_state.Object.IsValid;
            bool dead=networkReady?(bool)_state.IsDead:_stat!=null&&_stat.IsDead;
            Vector3 root = networkReady && _state.TryGetPresentationPosition(out var local)
                ? local : transform.position;
            if (_upperBoss)
            {
                var lower = root;
                root = BattleMonsterNetworkState.OtherBossRoot(lower);
                // Both routes use one projected centreline. Avoid double drawing the same silhouette.
                _renderer.enabled = (_field == null || (ResolveHitPoint(root) - ResolveHitPoint(lower)).sqrMagnitude > .16f);
            }
            UpdatePresentation(root,dead,Time.unscaledTime);
        }
        public void UpdatePresentation(Vector3 position,bool dead,float now)
        {
            if(_released||_stage==null)return;
            Vector3 delta=position-_previous;delta.y=0;_previous=position;
            float elapsed = Mathf.Max(0f, now - _lastViewAt);
            float deltaTime = Mathf.Min(elapsed, .1f);
            _lastViewAt = now;
            if(dead&&_deathAt<0)_deathAt=now;
            if(!dead&&_deathAt<0&&delta.sqrMagnitude>.000001f)
            {
                _distance+=Mathf.Min(delta.magnitude/Mathf.Max(.14f,_height*.2f),deltaTime*10f);
                _direction=Mathf.Abs(delta.x)>Mathf.Abs(delta.z)*.65f?1:delta.z>0?2:0;
                if (_fauna == null) _mirror=_direction==1&&delta.x<0;
                else
                {
                    if (_direction==1) _mirror = delta.x > 0;
                    _bankTarget = _direction == 1 ? 0f : Mathf.Sign(delta.z);
                    _lastMotionAt = now;
                }
            }
            float size = 1f;
            if (_fauna != null)
            {
                size = _height;
                // Render frames can repeat a network position. Hold the lean briefly
                // across tick gaps, then level out without advancing the stride.
                if (IsDying) _bank = 0f;
                else
                {
                    float still = now - _lastMotionAt;
                    if (still > .075f) _bank = Mathf.MoveTowards(_bank, 0f, Mathf.Min(still - .075f, elapsed) * 6f);
                    else _bank = Mathf.MoveTowards(_bank, _bankTarget, deltaTime * 7f);
                }
                _properties.SetVector("_Gait",new Vector4(_distance * 1.57f,now,_bank,IsDying?0f:1f));
            }
            else
            {
                int gait=IsDying?0:Mathf.FloorToInt(_distance)%4,index=gait*3+_direction;
                if(!_frames.TryGetValue(index,out var frame)){frame=BattlePresentationFrameCache.Acquire(_atlas,index,_height);if(frame==null)return;_frames.Add(index,frame);}
                _filter.sharedMesh=frame.Mesh;
                var rect=frame.Sprite.rect;
                _properties.SetVector("_Cell",new Vector4(rect.x,rect.y,rect.width,rect.height));
                _properties.SetTexture("_MainTex",frame.Sprite.texture);
            }
            Quaternion rotation = BattleSpriteGeometry.ViewRotation;
            _stage.SetPositionAndRotation(ArtworkFoot(position, rotation * (Vector3.up * (_height * ContactFraction)), _field), rotation);
            if (_health != null)
                _health.SharedTrackOffset = !_boss && _field != null && _fauna != null
                    ? _field.HealthOffset(position, HealthLane, (_fauna.Top - ContactFraction) * _height)
                    : default;
            Vector3 scale=transform.lossyScale;_stage.localScale=new Vector3((_mirror?-size:size)/Safe(scale.x),size/Safe(scale.y),1/Safe(scale.z));
            Opacity=IsDying?1-Mathf.Clamp01(now-_deathAt):Mathf.Clamp01((now-_revealAt)/.12f);
            if(IsDying&&_legacy!=null&&_legacy.sharedMaterial!=null)
            {
                Material legacy=_legacy.sharedMaterial;
                if(legacy.HasProperty("_Color"))Opacity=Mathf.Min(Opacity,legacy.GetColor("_Color").a);
                else if(legacy.HasProperty("_BaseColor"))Opacity=Mathf.Min(Opacity,legacy.GetColor("_BaseColor").a);
            }
            _properties.SetFloat("_Opacity",Opacity);
            if (_boss)
            {
                bool synced = _state != null && _state.Object != null && _state.Object.IsValid;
                float hp = synced ? _state.CurrentHp : _lastHp;
                float max = synced ? _state.MaxHp : _stat == null ? 0f : _stat.MaxHp;
                float ratio = max > 0f ? hp / max : 1f;
                bool armed = !IsDying && _trigger > 0f && max > 0f;
                // Division and addition can round the same percentage to opposite sides of the edge.
                float ceiling = _trigger + .12f;
                float warning = armed && ratio > _trigger && (ratio <= ceiling || Mathf.Approximately(ratio, ceiling))
                    ? 1f - (ratio - _trigger) / .14f : 0f;
                _properties.SetVector("_BossCue",new Vector4(warning, IsDying ? 1f-Opacity : 0f,
                    IsDying ? 0f : Mathf.Clamp01(1f-(now-_revealAt)/.35f),armed && ratio<=_trigger ? 1f : 0f));
            }
            float hit = IsDying ? 0f : Mathf.Clamp01((_flashUntil-now)/.09f);
            _properties.SetFloat("_Flash",_fauna != null ? hit * hit : hit > 0f ? 1f : 0f);
            _renderer.SetPropertyBlock(_properties);
            if (_health != null) _health.SetPresentationDead(IsDying);
        }
        private static float Safe(float x)=>Mathf.Abs(x)<.0001f?1:x;
        public void ReleaseArtwork()
        {
            if(_released)return;_released=true;
            if (OtherBody != null)
            {
                OtherBody.ReleaseArtwork();
                BattleSpriteGeometry.Release(OtherBody.gameObject);
                OtherBody = null;
            }
            if(_stat!=null){_stat.OnHpChanged-=HealthChanged;_stat.OnHpInitialized-=HealthInitialized;}
            if(_legacy!=null)_legacy.enabled=_legacyEnabled;
            if(_health!=null){_health.SetPresentationRenderer(_healthPrevious);_health.SetPresentationDead(_stat!=null&&_stat.IsDead);}
            _fauna?.Release(); _fauna = null;
            foreach(var frame in _frames.Values)frame.Dispose();_frames.Clear();
            BattleSpriteGeometry.Release(_stage==null?null:_stage.gameObject);
            _paint?.Release();
            _paint = null;
            HealthLane = 0;
            _stage=null;_renderer=null;_health=null;_state=null;_field=null;
        }
        private void OnDisable()=>ReleaseArtwork();
        private void OnDestroy()=>ReleaseArtwork();
    }
}
