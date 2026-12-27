using System.Collections.Generic;
using Fusion;
using MyDefense.Battle.Runtime;
using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Transient cosmetic notifications only. Initial snapshots create views but never replay birth/merge effects.</summary>
    [DefaultExecutionOrder(1400)]
    public sealed class BattleMonsterPresentationCoordinator:MonoBehaviour
    {
        private BattleRunnerLifecycle _lifecycle;
        private FusionKidnapBoardView _board;
        private BattleMonsterArtCatalog _catalog;
        private bool _subscribed;
        private readonly HashSet<BattleMonsterNetworkState> _ready=new();
        private readonly List<BattleMonsterNetworkState> _readyWork=new();
        private readonly Dictionary<BattleMonsterNetworkState,BattleMonsterArtView> _views=new();
        private readonly List<(int Owner, Vector3 Position)> _watchPoints = new(64);
        private float _nextWatch;
        private bool _crowded;
        private readonly List<PendingSpawn> _spawns=new();
        private readonly List<PendingMerge> _merges=new();
        private readonly BattlePresentationEventGate _gate=new();
        private readonly Dictionary<LaneType,FxSlot> _portals=new();
        private readonly List<FxSlot> _mergePool=new();
        private BattlePresentationFrameCache.Lease[] _portalFrames,_mergeFrames;
        private Material _fxMaterial;
        private BattleSessionContext _context;
        private string _session;
        private BattleFieldPerspective _perspective;
        private bool _perspectiveSearched;
        public int SpawnEffectCount {get;private set;}
        public int MergeEffectCount {get;private set;}

        internal int BossHealthPercent(string session, int wave)
        {
            // Do not reuse the previous wave's life bar during despawn, rejoin or scene changes.
            if (string.IsNullOrEmpty(session) || _session != session || _context != _lifecycle?.SessionContext) return -1;
            foreach (var state in _views.Keys)
            {
                if (state == null || state.Object == null || !state.Object.IsValid || !state.IsBoss ||
                    state.SpawnWave != wave || state.IsDead || state.MaxHp <= 0f || state.CurrentHp <= 0f) continue;
                return Mathf.Clamp(Mathf.CeilToInt(100f * state.CurrentHp / state.MaxHp), 1, 100);
            }
            return -1;
        }
        public void Initialize(BattleRunnerLifecycle lifecycle,FusionKidnapBoardView board)
        {
            if (_board != null) _board.MythicRevealed -= RevealMythic;
            _lifecycle=lifecycle;_board=board;
            if (_subscribed && _board != null) _board.MythicRevealed += RevealMythic;
            Resume();
        }

        // Selecting a card resolves one occupied slot. It is not a second material merge.
        private void RevealMythic(int player, int target)
        {
            SyncSession();
            if (_board == null || _context == null || !Current(_board.Authority, _session)) return;
            Transform tile = _board.TileAt(player, target);
            if (tile != null) PlayMerge(tile.position + Vector3.up * .30f, 4);
        }
        private void OnEnable(){if(_lifecycle!=null)Resume();}
        private void OnDisable()=>Suspend();
        private void OnDestroy()=>Suspend();
        public void Resume()
        {
            if(_subscribed)return;
            _catalog=Resources.Load<BattleMonsterArtCatalog>(BattleMonsterArtCatalog.ResourcePath);
            if(_catalog==null||!_catalog.Available){Debug.LogWarning("[BattlePresentation] Monster/portal/merge artwork catalog unavailable. Generate Battle Presentation Refinement Assets.");return;}
            _fxMaterial=new Material(_catalog.EffectShader);
            _portalFrames=Frames(_catalog.Portal);_mergeFrames=Frames(_catalog.Merge);
            BattleMonsterNetworkState.PresentationReady+=Ready;BattleMonsterNetworkState.PresentationRemoved+=Removed;
            BattleWaveStateAuthority.PresentationReset+=ResetFromAuthority;
            BattleWaveStateAuthority.PresentationSpawnAccepted+=SpawnAccepted;BattleWaveStateAuthority.PresentationMergeAccepted+=MergeAccepted;
            if (_board != null) _board.MythicRevealed += RevealMythic;
            _subscribed=true;
            foreach(GameObject root in gameObject.scene.GetRootGameObjects())
                foreach(var state in root.GetComponentsInChildren<BattleMonsterNetworkState>(true))
                    if(state.Object!=null&&state.Object.IsValid)Ready(state);
        }
        private static BattlePresentationFrameCache.Lease[] Frames(BattlePresentationAtlas atlas)
        {var result=new BattlePresentationFrameCache.Lease[atlas.Count];for(int i=0;i<result.Length;i++)result[i]=BattlePresentationFrameCache.Acquire(atlas,i,1);return result;}
        private bool SameSession(BattleWaveStateAuthority sender)=>sender!=null&&sender.gameObject.scene==gameObject.scene
            &&(_lifecycle?.Runner==null||sender.Runner==_lifecycle.Runner);
        private bool Current(BattleWaveStateAuthority sender,string session)=>SameSession(sender)&&!string.IsNullOrWhiteSpace(session)&&session==_lifecycle?.SessionContext?.BattleSessionId;
        private void SyncSession()
        {
            var context=_lifecycle?.SessionContext;if(ReferenceEquals(context,_context))return;
            ClearSession();_context=context;_session=context?.BattleSessionId;
            foreach(GameObject root in gameObject.scene.GetRootGameObjects())foreach(var state in root.GetComponentsInChildren<BattleMonsterNetworkState>(true))
                if(state.Object!=null&&state.Object.IsValid)Ready(state);
        }
        private void Ready(BattleMonsterNetworkState state)
        {if(this!=null&&state!=null&&state.gameObject.scene==gameObject.scene&&(_lifecycle?.Runner==null||state.Runner==_lifecycle.Runner))_ready.Add(state);}
        private void Removed(BattleMonsterNetworkState state)
        {if(this==null)return;_ready.Remove(state);if(_views.TryGetValue(state,out var view)){if(view!=null){view.ReleaseArtwork();view.enabled=false;}_views.Remove(state);}}
        private void ResetFromAuthority(BattleWaveStateAuthority sender){if(this!=null&&SameSession(sender))ClearSession();}
        private void SpawnAccepted(BattleWaveStateAuthority sender,string session,ulong sequence,NetworkId objectId,ulong runtimeId,int tick)
        {
            if(this==null||sender==null||sender.Runner==null)return;
            var timing=new BattleSpawnPresentationTime(tick,sender.Runner.Tick.Raw,sender.Runner.DeltaTime,Time.realtimeSinceStartupAsDouble);
            QueueSpawn(sender,session,sequence,objectId,runtimeId,timing);
        }
        private void QueueSpawn(BattleWaveStateAuthority sender,string session,ulong sequence,NetworkId objectId,ulong runtimeId,BattleSpawnPresentationTime timing)
        {
            if(this==null)return;SyncSession();if(!Current(sender,session)||!_gate.AcceptSpawn(sequence,runtimeId))return;
            _spawns.Add(new PendingSpawn{Sender=sender,Session=session,Sequence=sequence,ObjectId=objectId,RuntimeId=runtimeId,Timing=timing});
        }
        private void MergeAccepted(BattleWaveStateAuthority sender,string session,ulong sequence,int player,int source,int target)
        {
            if(this==null)return;SyncSession();if(!Current(sender,session)||!_gate.AcceptMerge(sequence,source,target))return;
            _merges.Add(new PendingMerge{Sender=sender,Session=session,Player=player,Target=target,Deadline=Time.unscaledTime+.5f});
        }
        private void LateUpdate()
        {
            if(!_subscribed)return;
            SyncSession();
            _readyWork.Clear();_readyWork.AddRange(_ready);
            foreach(var state in _readyWork)
            {
                if(state==null){_ready.Remove(state);continue;}
                if(state.Object==null||!state.Object.IsValid||!state.IsInitialized)continue;
                if(!string.IsNullOrEmpty(_session)&&state.BattleSessionId.ToString()!=_session){_ready.Remove(state);continue;}
                if(_views.ContainsKey(state)){_ready.Remove(state);continue;}
                var view=state.GetComponent<BattleMonsterArtView>();if(view==null)view=state.gameObject.AddComponent<BattleMonsterArtView>();
                view.enabled=true;
                float warning = 0f;
                if (state.IsBoss && _board != null && _board.Authority != null && _board.Authority.Executor != null)
                    warning = _board.Authority.Executor.BossWarningRatio(state.SpawnWave);
                var field = PlanetBattlefieldView.ForSession(_lifecycle);
                if(!view.Configure(_catalog,state.MonsterId.ToString(),state.PresentationScale,state,_context?.MapId,warning,field))
                    Debug.LogWarning("[BattlePresentation] No authored Monster mapping for "+state.MonsterId);
                else
                {
                    view.SetCrowded(_crowded);
                    _views.Add(state,view);
                }
                _ready.Remove(state);
            }
            UpdateHealthDensity();
            UpdateWatchDirections();
            for(int i=_spawns.Count-1;i>=0;i--)
            {
                PendingSpawn pending=_spawns[i];
                if(!Current(pending.Sender,pending.Session)||pending.Sender.Runner==null||!pending.Sender.Runner.IsRunning){_spawns.RemoveAt(i);continue;}
                bool found=pending.Sender.Runner.TryFindObject(pending.ObjectId,out NetworkObject obj);
                var state=found?obj.GetComponent<BattleMonsterNetworkState>():null;
                bool initialized=state!=null&&state.Object!=null&&state.Object.IsValid&&state.IsInitialized;
                bool hasView=initialized&&_views.ContainsKey(state);
                bool fresh=pending.Timing.TryGetAge(Time.realtimeSinceStartupAsDouble,out float age);
                LaneType lane=default;Vector3 anchor=default;
                bool placed=hasView&&TryPortalAnchor(pending.Sender,state,out lane,out anchor);
                var decision=BattlePresentationReadiness.Spawn(found,initialized,initialized&&state.RuntimeMonsterId==pending.RuntimeId,initialized&&state.IsDead,hasView,placed,!fresh);
                if(decision==BattleVisualReadiness.Wait)continue;
                if(decision==BattleVisualReadiness.Skip){_spawns.RemoveAt(i);continue;}
                PresentSpawn(lane, anchor, pending.Sequence, _views[state], age, Time.unscaledTime);
                if (state.SharedBoss && _views[state].OtherBody != null &&
                    TryLaneAnchor(LaneType.Player2Lane, out var upper))
                    PresentSpawn(LaneType.Player2Lane, upper, pending.Sequence, _views[state].OtherBody, age, Time.unscaledTime);
                _spawns.RemoveAt(i);
            }
            for(int i=_merges.Count-1;i>=0;i--)
            {
                PendingMerge merge=_merges[i];
                if(!Current(merge.Sender,merge.Session)){_merges.RemoveAt(i);continue;}
                Transform tile=_board==null?null:_board.TileAt(merge.Player,merge.Target);
                if (tile != null)
                {
                    var unit = _board.UnitAt(merge.Player, merge.Target);
                    string name = unit != null && unit.TryGetComponent<UnitData>(out var data) ? data.grade : null;
                    int grade = name switch { "EPIC" => 1, "UNIQUE" => 2, "LEGEND" => 3, _ => 0 };
                    PlayMerge(tile.position + Vector3.up * .20f, grade);
                    _merges.RemoveAt(i);
                }
                else if(Time.unscaledTime>=merge.Deadline)_merges.RemoveAt(i);
            }
            foreach(var pair in _portals)
            {
                FxSlot slot=pair.Value;float age=Time.unscaledTime-slot.BurstAt;
                int index=age>=0&&age<.4f?4+Mathf.Min(3,(int)(age*10)):((int)(Time.unscaledTime*5)%4);
                slot.Draw(_portalFrames[index].Sprite,slot.Position,Quaternion.Euler(90,0,0),1.3f,1);
            }
            foreach(FxSlot slot in _mergePool)
            {
                float age=Time.unscaledTime-slot.BurstAt;
                float t = age / slot.Duration;
                if (t < 0f || t >= 1f) { slot.Hide(); continue; }
                float pulse = Mathf.Sin(t * Mathf.PI);
                float size = 1.14f + slot.Grade * .105f + pulse * (slot.Grade == 4 ? .48f : .19f);
                Vector3 at = slot.Position + Vector3.up * (slot.Grade == 4 ? .36f * t : 0f);
                slot.Draw(_mergeFrames[Mathf.Min(5,(int)(t*6))].Sprite,at,BattleSpriteGeometry.ViewRotation,
                    size, 1f - Mathf.SmoothStep(.08f, 1f, t));
            }
        }
        // Hysteresis keeps the HUD steady while new arrivals replace defeated monsters.
        private void UpdateHealthDensity()
        {
            bool crowded = _crowded ? _views.Count > 24 : _views.Count >= 32;
            if (crowded == _crowded) return;
            _crowded = crowded;
            foreach (var view in _views.Values) if (view != null) view.SetCrowded(crowded);
        }

        // A local glance at nearby movement, independent of the combat target and attack schedule.
        // Use the already remapped view positions and never face the other player's private lane.
        private void UpdateWatchDirections()
        {
            if (_board == null || _views.Count == 0 || Time.unscaledTime < _nextWatch) return;
            var authority = _board.Authority;
            if (authority == null || !authority.IsSpawnedForAccess) return;
            _nextWatch = Time.unscaledTime + .12f;
            _watchPoints.Clear();
            var p1 = authority.Player1UserId;
            var p2 = authority.Player2UserId;
            int local = authority.Runner != null ? authority.GetNetworkedPlayerSlot(authority.Runner.LocalPlayer) : 0;
            foreach (var pair in _views)
            {
                var state = pair.Key;
                if (state == null || state.Object == null || !state.Object.IsValid || state.IsDead ||
                    pair.Value == null || pair.Value.IsDying) continue;
                int owner = 0;
                if (state.LanePolicy == BattleMonsterLanePolicy.EACH_FIELD)
                {
                    var id = state.FieldOwnerPlayerId;
                    if (id.Equals(p1)) owner = 1;
                    else if (id.Equals(p2)) owner = 2;
                    else continue;
                }
                // Only the distant player's HP takes the outer row. The two paths stay coincident.
                pair.Value.HealthLane = owner != 0 && (local is 1 or 2) && p2.Length > 0
                    ? (owner == local ? 1 : 2) : 0;
                state.TryGetPresentationPosition(out var localRoot);
                if (state.SharedBoss && local is 1 or 2)
                {
                    _watchPoints.Add((local, pair.Value.ResolveHitPoint(localRoot)));
                    _watchPoints.Add((3 - local, pair.Value.ResolveHitPoint(BattleMonsterNetworkState.OtherBossRoot(localRoot))));
                    continue;
                }
                _watchPoints.Add((owner, pair.Value.ResolveHitPoint(localRoot)));
            }
            if (_watchPoints.Count == 0) return;
            var units = _board.VisibleUnits;
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit == null || !unit.TryGetComponent<UnitData>(out var data) ||
                    !FusionKidnapBoardView.TryDecodeUnitServerId(data.serverId, out int player, out _) ||
                    !unit.TryGetComponent<BattleUnitArtView>(out var view) || !view.UsesBoardSheet) continue;
                Vector3 origin = unit.transform.position;
                float best = 5.5f * 5.5f;
                int nearest = -1;
                for (int j = 0; j < _watchPoints.Count; j++)
                {
                    var point = _watchPoints[j];
                    if (point.Owner != 0 && point.Owner != player) continue;
                    Vector3 delta = point.Position - origin;
                    float distance = delta.x * delta.x + delta.z * delta.z;
                    if (distance >= best) continue;
                    best = distance;
                    nearest = j;
                }
                if (nearest >= 0) view.Watch(_watchPoints[nearest].Position);
            }
        }

        private bool TryPortalAnchor(BattleWaveStateAuthority authority,BattleMonsterNetworkState state,out LaneType lane,out Vector3 anchor)
        {
            lane=LaneType.BossSharedLane;anchor=default;
            int local=authority.GetNetworkedPlayerSlot(authority.Runner.LocalPlayer);
            if(!_perspectiveSearched)
            {
                _perspectiveSearched=true;
                foreach(GameObject root in gameObject.scene.GetRootGameObjects())
                {var found=root.GetComponentInChildren<BattleFieldPerspective>(true);if(found!=null){_perspective=found;break;}}
            }
            int ownerSlot=0;
            if(state.LanePolicy==BattleMonsterLanePolicy.EACH_FIELD)
            {
                string owner=state.FieldOwnerPlayerId.ToString();
                if(owner==authority.Player1UserId.ToString())ownerSlot=1;
                else if(owner==authority.Player2UserId.ToString())ownerSlot=2;else return false;
            }
            if(!BattlePresentationReadiness.TryLane(local,_perspective!=null&&_perspective.IsApplied,state.LanePolicy,ownerSlot,out lane))return false;
            return TryLaneAnchor(lane, out anchor);
        }
        private bool TryLaneAnchor(LaneType lane, out Vector3 anchor)
        {
            anchor = default;
            var path=PathManager.Instance==null?null:PathManager.Instance.GetPath(lane);
            if(path==null||path.Count<2)return false;
            anchor=new Vector3(path[0].position.x,.027f,path[0].position.z);
            var field = PlanetBattlefieldView.ForSession(_lifecycle);
            if (field != null) anchor = field.ProjectLane(anchor, 0f);
            return true;
        }
        private void PresentSpawn(LaneType lane, Vector3 anchor, ulong sequence, BattleMonsterArtView view, float age, float now)
        {
            FxSlot portal = Portal(lane);
            // Objects can become drawable in a different order from their authority notifications.
            if (sequence > portal.LatestSpawnSequence)
            {
                portal.LatestSpawnSequence = sequence;
                float burstAt = now - age;
                if (burstAt > portal.BurstAt)
                {
                    portal.BurstAt = burstAt;
                    portal.Position = anchor;
                }
            }
            if (age < .12f) view.RevealLiveSpawn(age);
            SpawnEffectCount++;
        }

        private FxSlot Portal(LaneType lane)
        {if(!_portals.TryGetValue(lane,out var slot)){slot=new FxSlot(transform,_fxMaterial,"Lane spawn portal",-2);_portals.Add(lane,slot);}return slot;}
        private void PlayMerge(Vector3 position, int grade)
        {
            FxSlot available=null;foreach(var slot in _mergePool)if(Time.unscaledTime-slot.BurstAt>=slot.Duration){available=slot;break;}
            if(available==null&&_mergePool.Count<8){available=new FxSlot(transform,_fxMaterial,"Accepted merge",5);_mergePool.Add(available);}
            if (available == null) return;
            available.Position = position;
            available.Grade = grade;
            available.BurstAt = Time.unscaledTime;
            if (grade < 4) MergeEffectCount++;
        }
        public void ClearSession()
        {
            _gate.Clear();_ready.Clear();_spawns.Clear();_merges.Clear();
            _watchPoints.Clear();
            _nextWatch = 0f;
            _crowded = false;
            foreach(var view in _views.Values)if(view!=null){view.ReleaseArtwork();view.enabled=false;}_views.Clear();
            foreach(var portal in _portals.Values)portal.Dispose();_portals.Clear();
            foreach(var slot in _mergePool)slot.Dispose();_mergePool.Clear();
        }
        public void Suspend()
        {
            if(_subscribed)
            {
                BattleMonsterNetworkState.PresentationReady-=Ready;BattleMonsterNetworkState.PresentationRemoved-=Removed;
                BattleWaveStateAuthority.PresentationReset-=ResetFromAuthority;BattleWaveStateAuthority.PresentationSpawnAccepted-=SpawnAccepted;
                BattleWaveStateAuthority.PresentationMergeAccepted-=MergeAccepted;
                if (_board != null) _board.MythicRevealed -= RevealMythic;
            }
            _subscribed=false;ClearSession();
            if(_portalFrames!=null)foreach(var frame in _portalFrames)frame?.Dispose();if(_mergeFrames!=null)foreach(var frame in _mergeFrames)frame?.Dispose();
            _portalFrames=null;_mergeFrames=null;BattleSpriteGeometry.Release(_fxMaterial);_fxMaterial=null;
        }
        private struct PendingSpawn{public BattleWaveStateAuthority Sender;public string Session;public ulong Sequence;public NetworkId ObjectId;public ulong RuntimeId;public BattleSpawnPresentationTime Timing;}
        private struct PendingMerge{public BattleWaveStateAuthority Sender;public string Session;public int Player,Target;public float Deadline;}
        private sealed class FxSlot
        {
            private readonly SpriteRenderer _renderer;
            public float BurstAt=-100;
            public int Grade;
            public float Duration => Grade == 4 ? .68f : .32f + Grade * .045f;
            public ulong LatestSpawnSequence;
            public Vector3 Position;
            public FxSlot(Transform parent,Material material,string name,int order)
            {var go=new GameObject(name);go.transform.SetParent(parent,false);_renderer=go.AddComponent<SpriteRenderer>();_renderer.sharedMaterial=material;_renderer.sortingOrder=order;_renderer.enabled=false;}
            public void Draw(Sprite sprite,Vector3 position,Quaternion rotation,float scale,float alpha)
            {
                Color hue = Grade switch
                {
                    1 => new Color(.76f,.66f,1f), 2 => new Color(1f,.81f,.34f),
                    3 => new Color(.46f,1f,.71f), 4 => new Color(1f,.49f,.81f), _ => Color.white
                };
                hue.a = alpha;
                _renderer.sprite=sprite;_renderer.color=hue;
                _renderer.transform.SetPositionAndRotation(position,rotation);
                _renderer.transform.localScale=Vector3.one*scale;_renderer.enabled=true;
            }
            public void Hide()=>_renderer.enabled=false;
            public void Dispose()=>BattleSpriteGeometry.Release(_renderer.gameObject);
        }
    }
    public readonly struct BattleSpawnPresentationTime
    {
        private readonly double _spawnedAt;

        public BattleSpawnPresentationTime(int spawnTick,int rpcTick,float tickDuration,double receivedAt)
        {
            // Fusion's tick inside the RPC and its predicted tick during LateUpdate use different timelines.
            int elapsedTicks = Mathf.Max(0, unchecked(rpcTick - spawnTick));
            _spawnedAt = receivedAt - elapsedTicks * (double)tickDuration;
        }

        public bool TryGetAge(double now,out float age)
        {
            age = (float)System.Math.Max(0d, now - _spawnedAt);
            return age <= .35f;
        }
    }

    public sealed class BattlePresentationEventGate
    {
        private readonly HashSet<ulong> _events=new(),_monsters=new();
        public bool AcceptMerge(ulong sequence,int source,int target)=>source>=0&&source<24&&target>=0&&target<24&&source!=target&&sequence>0&&_events.Add(sequence);
        public bool AcceptSpawn(ulong sequence,ulong runtime)=>sequence>0&&runtime>0&&!_monsters.Contains(runtime)&&_events.Add(sequence)&&_monsters.Add(runtime);
        public void Clear(){_events.Clear();_monsters.Clear();}
    }
    public enum BattleVisualReadiness {Wait,Skip,Ready}
    public static class BattlePresentationReadiness
    {
        public static BattleVisualReadiness Spawn(bool exists,bool initialized,bool sameIdentity,bool dead,bool view,bool placement,bool expired)
        {
            if(expired||initialized&&(!sameIdentity||dead))return BattleVisualReadiness.Skip;
            return exists&&initialized&&view&&placement?BattleVisualReadiness.Ready:BattleVisualReadiness.Wait;
        }
        public static bool TryLane(int local,bool perspective,BattleMonsterLanePolicy policy,int owner,out LaneType lane)
        {
            lane=LaneType.BossSharedLane;if(local!=1&&local!=2||local==2&&!perspective)return false;
            if(policy==BattleMonsterLanePolicy.BOSS_SHARED){lane=LaneType.Player1Lane;return true;}
            if(owner!=1&&owner!=2)return false;
            int displayed=local==2?3-owner:owner;lane=displayed==1?LaneType.Player1Lane:LaneType.Player2Lane;return true;
        }
    }
}
