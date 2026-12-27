using System;
using System.Collections.Generic;
using MyDefense.Battle.Combat;
using MyDefense.Shared.Contracts;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Picking, grade/merge hints and a render-only pending preview. Never changes board state or logical roots.</summary>
    [DefaultExecutionOrder(-40)]
    public sealed class BattleBoardInteractionPresentation : MonoBehaviour
    {
        private FusionKidnapBoardView _view;
        private BattleWaveStateAuthority _authority;
        private readonly Dictionary<GameObject,Badge> _badges=new();
        private readonly List<GameObject> _stale=new();
        private uint _drawPass;
        private Canvas _canvas;
        private const float TileWidth = 1.02f;
        private const float RootHeight = .735f;
        private SelectionLight _light;
        private BattleGradeFootlights _footlights;
        private int _pickFrame=-1;
        private Vector2 _pickPosition;
        private FusionKidnapUnitDrag _picked;
        private RenderPreview _preview;
        private int _selectedSlot=-1;
        private int _selectedPlayer;
        private uint _generation;
        private static readonly ProfilerMarker PickMarker=new("Battle.Board.Pick");
        public int PhysicsPickCount {get;private set;}
        public int SelectedSlot=>_selectedSlot;
        public long SelectionAlienId {get;private set;}
        public string SelectionDetail {get;private set;}="";
        public string SelectionDna {get;private set;}="";
        public string ActiveDnaType { get; private set; }
        public string SelectionAction {get;private set;}="";
        private float _timedOutUntil;
        public bool HasPending=>_preview!=null&&_preview.Pending;
        internal bool HasPreview => _preview != null;
        public Vector3 PreviewPosition=>_preview==null?Vector3.zero:_preview.Position;

        public void Initialize(FusionKidnapBoardView view,BattleWaveStateAuthority authority)
        {
            if(_view!=null)_view.UnitViewChanged-=UnitChanged;
            if (_authority != null) _authority.LocalMythicMergeRejected -= RejectMythic;
            _view=view;_authority=authority;
            if (isActiveAndEnabled && _authority != null) _authority.LocalMythicMergeRejected += RejectMythic;
            if(_view!=null){_view.UnitViewChanged-=UnitChanged;_view.UnitViewChanged+=UnitChanged;}
            if(_canvas==null)
            {
                _footlights = BattleGradeFootlights.Create(transform);
                var go=new GameObject("Battle grade and merge hints",typeof(RectTransform),typeof(Canvas));
                go.transform.SetParent(transform,false);_canvas=go.GetComponent<Canvas>();_canvas.renderMode=RenderMode.ScreenSpaceOverlay;_canvas.sortingOrder=55;
                _canvas.gameObject.SetActive(false);
            }
        }
        private void OnEnable()
        {
            BattleProjectileSpawner.PresentationSessionReset += SessionReset;
            if (_view != null) { _view.UnitViewChanged -= UnitChanged; _view.UnitViewChanged += UnitChanged; }
            if (_authority != null) _authority.LocalMythicMergeRejected += RejectMythic;
        }
        private void OnDisable()
        {
            BattleProjectileSpawner.PresentationSessionReset -= SessionReset;
            if (_view != null) _view.UnitViewChanged -= UnitChanged;
            if (_authority != null) _authority.LocalMythicMergeRejected -= RejectMythic;
            CancelAll();
            _footlights?.Hide();
            if (_canvas != null) _canvas.gameObject.SetActive(false);
        }
        private void OnDestroy()
        {
            CancelAll();
            _light?.Dispose();
            _light = null;
            _footlights?.Dispose();
            _footlights = null;
            BattleSpriteGeometry.Release(_canvas == null ? null : _canvas.gameObject);
        }
        private void SessionReset(BattleProjectileSpawner sender)
        {
            if (sender == null || sender.gameObject.scene != gameObject.scene) return;
            CancelAll();
            _footlights?.Hide();
        }

        private bool LocalActive(out int player)
        {
            player=0;
            if(_authority==null||!_authority.IsSpawnedForAccess||_authority.Runner==null)return false;
            player=_authority.GetNetworkedPlayerSlot(_authority.Runner.LocalPlayer);
            if(player!=1&&player!=2)return false;
            PlayerBattleState state=player==1?_authority.Player1BattleState:_authority.Player2BattleState;
            return BattleHudPresentation.AllowsCommands(_authority.Runner.IsRunning,_authority.MatchState,state)&&!_authority.IsMythicChoiceActive(player);
        }
        public bool CanManipulate(int player)=>LocalActive(out int local)&&local==player;

        private void Update()
        {
            if(_view==null)return;
            if(!LocalActive(out int player))
            { if(_preview!=null||_selectedSlot>=0)CancelAll(); return; }
            TickPreview(Time.unscaledTime);
            var touch = Touchscreen.current?.primaryTouch;
            bool touchDown = touch != null && touch.press.wasPressedThisFrame;
            if (!HasPending && (touchDown || Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame))
            {
                Vector2 position = touchDown ? touch.position.ReadValue() : Mouse.current.position.ReadValue();
                if (BattleHudPresentation.BlocksWorldInput(position)) return;
                FusionKidnapUnitDrag pick=Pick(position);
                SelectUnit(pick, player);
            }
        }
        internal void SelectUnit(FusionKidnapUnitDrag pick, int player)
        {
            if (HasPending) return;
            _timedOutUntil = 0f;
            _selectedSlot = pick == null ? -1 : pick.SlotIndex;
            _selectedPlayer = player;
            if (pick != null) _view.SelectMythicIfApplicable(player, pick.SlotIndex);
        }
        private void UnitChanged(GameObject unit)
        {
            if(_preview==null||_preview.Drag==null||_preview.Drag.gameObject!=unit)return;
            if(_preview.IsStale||_preview.Drag.SlotIndex!=_preview.SourceSlot)
            {_selectedSlot=_preview.Drag.SlotIndex;CancelActivePreview();}
        }
        private void TickPreview(float now)
        {
            if(_preview==null)return;
            if (_preview.IsStale || _preview.Pending && _preview.Drag.SlotIndex != _preview.SourceSlot)
                CancelActivePreview();
            else if (_preview.Pending && now >= _preview.Deadline)
            {
                _timedOutUntil = now + 2f;
                CancelActivePreview();
            }
        }

        private void RejectMythic(int player, int source, int target)
        {
            if (!HasPending || _preview.Drag == null || _preview.Drag.PlayerSlot != player
                || _preview.SourceSlot != source || _preview.TargetSlot != target) return;
            EndPreview();
            _timedOutUntil = 0f;
        }

        public FusionKidnapUnitDrag Pick(Vector2 position)
        {
            if(!LocalActive(out int player))return null;
            return ResolvePick(Camera.main,position,player);
        }
        private FusionKidnapUnitDrag ResolvePick(Camera camera,Vector2 position,int player)
        {
            if(BattleHudPresentation.BlocksWorldInput(position))return null;
            if(_pickFrame==Time.frameCount&&_pickPosition==position)return _picked;
            _pickFrame=Time.frameCount;_pickPosition=position;_picked=null;
            if(camera==null||!camera.pixelRect.Contains(position))return null;
            using(PickMarker.Auto())
            {
                PhysicsPickCount++;
                if(Physics.Raycast(camera.ScreenPointToRay(position),out RaycastHit hit))
                {
                    var drag=hit.collider.GetComponentInParent<FusionKidnapUnitDrag>();
                    if (drag != null && drag.PlayerSlot == player && drag.gameObject.scene == gameObject.scene
                        && TileRect(camera, drag.transform.position).Contains(position)) _picked = drag;
                }
                if(_picked==null)
                {
                    float best=float.MaxValue;
                    foreach(GameObject unit in _view.VisibleUnits)
                    {
                        if(unit==null)continue;
                        var drag=unit.GetComponent<FusionKidnapUnitDrag>();if(drag==null||drag.PlayerSlot!=player)continue;
                        var art=unit.GetComponent<BattleUnitArtView>();
                        if(art==null||!art.TryGetBodyBounds(out Bounds body))
                        {
                            var sprite = unit.GetComponent<BattleBoardDnaSprite>();
                            if (sprite == null || !sprite.TryGetBodyBounds(out body)) continue;
                        }
                        // A wide wing or a tall helmet may overhang an empty neighbouring tile.
                        if (!ScreenRect(camera, body).Contains(position)
                            || !TileRect(camera, unit.transform.position).Contains(position)) continue;
                        float distance=((Vector2)camera.WorldToScreenPoint(unit.transform.position)-position).sqrMagnitude;
                        if(distance<best){best=distance;_picked=drag;}
                    }
                }
            }
            return _picked;
        }

        public bool BeginPreview(FusionKidnapUnitDrag drag)
        {
            if(HasPending)return false;
            if(drag==null||!LocalActive(out int player)||drag.PlayerSlot!=player)return false;
            EndPreview();_selectedSlot=drag.SlotIndex;_selectedPlayer=player;
            _preview=new RenderPreview(drag,_generation);return true;
        }
        public void MovePreview(FusionKidnapUnitDrag drag,Vector3 position)
        { if(_preview!=null&&_preview.Drag==drag)_preview.Move(position); }
        public void Await(FusionKidnapUnitDrag drag,int targetSlot)
        {
            if(_preview==null||_preview.Drag!=drag)return;
            Transform tile=_view.TileAt(drag.PlayerSlot,targetSlot);
            if(tile==null){EndPreview();return;}
            _preview.Move(new Vector3(tile.position.x,drag.transform.position.y,tile.position.z));
            _preview.Pending=true;_preview.TargetSlot=targetSlot;_preview.Deadline=Time.unscaledTime+1.5f;
        }
        public void Acknowledge(GameObject source,int player,int from,int to)
        {
            if(_preview==null||_preview.Generation!=_generation||_preview.Drag==null||_preview.Drag.gameObject!=source
                ||_preview.Drag.PlayerSlot!=player||_preview.SourceSlot!=from||_preview.TargetSlot!=to)return;
            EndPreview();_selectedSlot=to;_selectedPlayer=player;
        }
        public void CancelPreview(FusionKidnapUnitDrag drag)
        {if(_preview!=null&&_preview.Drag==drag)EndPreview();}
        private void EndPreview(){_preview?.Dispose();_preview=null;}
        private void CancelActivePreview(){FusionKidnapUnitDrag drag=_preview?.Drag;EndPreview();if(drag!=null)drag.CancelPresentationInput();}
        public void CancelAll()
        {
            _light?.Hide();
            foreach (Badge badge in _badges.Values) badge.HideFocus();
            _generation++; CancelActivePreview();
            if (_picked != null) _picked.CancelPresentationInput();
            _picked = null; _selectedSlot = -1; _selectedPlayer = 0; _timedOutUntil = 0;
            SelectionAlienId = 0;
            SelectionDetail = SelectionAction = SelectionDna = ""; ActiveDnaType = null; _pickFrame = -1;
        }

        public static string DnaCaption(string type) => type switch
        {
            "GIANT" => "거대화 DNA",
            "BERSERK" => "광폭 DNA",
            "SWIFT" => "신속 DNA",
            "TOXIC" => "독성 DNA",
            "GREEDY" => "약탈 DNA",
            "OBESE" => "비만 DNA",
            "FROZEN" => "빙결 DNA",
            "BLANK" => "꽝 DNA",
            null or "" or "NONE" => "DNA 없음",
            _ => "DNA  " + type
        };

        public static string MergeHint(byte grade, int partners, int mythicCount)
        {
            if (grade == 4) return "최고 등급";
            if (partners == 0) return "합성 짝 없음";
            if (grade == 3 && mythicCount < 0) return "신화 정보 수신 중";
            if (grade == 3 && mythicCount < 3) return $"전투 후보 부족  {mythicCount}/3";
            return $"합성 가능  {partners}";
        }

        public static bool IsMergePartner(int source,int target,bool sourceOccupied,bool targetOccupied,long sourceId,long targetId,byte sourceGrade,byte targetGrade,
            bool localActive,bool choiceActive,bool sourceInjector,bool targetInjector)
            =>localActive&&!choiceActive&&!sourceInjector&&!targetInjector&&BattleWaveStateAuthority.CanMerge(source,target,sourceOccupied,targetOccupied,sourceId,targetId,sourceGrade,targetGrade);
        public static Color32 GradeColor(byte grade) => grade switch
        {
            0 => new Color32(220,229,232,255),
            1 => new Color32(189,101,242,255),
            2 => new Color32(245,196,81,255),
            3 => new Color32(66,232,135,255),
            4 => new Color32(255,79,131,255),
            _ => default
        };

        private void LateUpdate()
        {
            if(_canvas==null)return;
            Camera camera = Camera.main;
            if (!isActiveAndEnabled || _view == null || _authority == null || !_authority.IsSpawnedForAccess || camera == null)
            {
                _light?.Hide();
                _footlights?.Hide();
                _canvas.gameObject.SetActive(false);
                return;
            }
            _canvas.gameObject.SetActive(true);
            bool lit = false;
            bool canAct=LocalActive(out int local);int partners=0;
            int mythics = canAct ? _authority.MythicChoicesForHint(local) : -1;
            _drawPass++;
            _footlights?.Begin();
            foreach(GameObject unit in _view.VisibleUnits)
            {
                if(unit==null || !unit.activeInHierarchy)continue;
                var drag=unit.GetComponent<FusionKidnapUnitDrag>();if(drag==null)continue;
                int p=drag.PlayerSlot,slot=drag.SlotIndex;byte grade=_authority.GetBoardGrade(p,slot);
                if (!_authority.IsBoardOccupied(p,slot)) continue;
                if (!_badges.TryGetValue(unit, out Badge badge))
                {
                    badge = new Badge(_canvas.transform, unit.GetComponent<UnitData>(), _footlights);
                    _badges.Add(unit, badge);
                }
                badge.LastDrawPass = _drawPass;
                if (grade == 4 && (_authority.GetBoardAlienId(p, slot) is 31 or 32) &&
                    unit.TryGetComponent<BattleUnitArtView>(out var troupe))
                {
                    // Reversed boards have the same horizontal neighbours. Never wrap across rows.
                    troupe.TightFormation = (slot % 6 > 0 && _authority.IsBoardOccupied(p,slot-1))
                        || (slot % 6 < 5 && _authority.IsBoardOccupied(p,slot+1));
                }
                bool selected=canAct&&p==local&&p==_selectedPlayer&&slot==_selectedSlot;
                bool partner=false;
                if(p==local&&_selectedPlayer==local&&_selectedSlot>=0)
                    partner=IsMergePartner(_selectedSlot,slot,_authority.IsBoardOccupied(p,_selectedSlot),_authority.IsBoardOccupied(p,slot),
                        _authority.GetBoardAlienId(p,_selectedSlot),_authority.GetBoardAlienId(p,slot),_authority.GetBoardGrade(p,_selectedSlot),grade,
                        canAct,_authority.IsMythicChoiceActive(p),_authority.IsBoardInjector(p,_selectedSlot),_authority.IsBoardInjector(p,slot));
                if (partner)
                {
                    partners++;
                    if (grade == 3 && mythics < 3) partner = false;
                }
                Vector3 root=_preview!=null&&_preview.Drag==drag?_preview.Position:unit.transform.position;
                var mutation = (BattleMutationState)_authority.GetBoardMutationState(p,slot);
                if (mutation == BattleMutationState.INJECTOR) grade = byte.MaxValue;
                bool activeDna = mutation == BattleMutationState.ACTIVE;
                if (badge.Draw(camera, root, grade, selected, partner, activeDna))
                {
                    _light ??= new SelectionLight(transform);
                    _light.Show(root - Vector3.up * RootHeight, activeDna);
                    lit = true;
                }
            }
            _footlights?.End();
            // The board can clear its list on reset before Unity actually destroys the units.
            _stale.Clear();
            foreach (var pair in _badges)
                if (pair.Value.LastDrawPass != _drawPass) _stale.Add(pair.Key);
            foreach (GameObject key in _stale)
            {
                _badges[key].Dispose();
                _badges.Remove(key);
            }
            if (!lit) _light?.Hide();
            if (canAct && _selectedSlot >= 0 && _selectedPlayer == local && _authority.IsBoardOccupied(local, _selectedSlot))
            {
                bool injector = _authority.IsBoardInjector(local, _selectedSlot);
                long id = _authority.GetBoardAlienId(local, _selectedSlot);
                byte grade = _authority.GetBoardGrade(local, _selectedSlot);
                string name = BattleRosterArt.Label(id) ?? (grade == 4 ? $"미스틱 {id}" : $"왹져 #{id}");
                string rank = grade switch { 0 => "노말", 1 => "에픽", 2 => "유니크", 3 => "레전더리", 4 => "신화", _ => "" };
                SelectionAlienId = injector ? 0 : id;
                SelectionDetail = injector ? "변이 인젝터" : $"{name} · {rank}";
                string dna = _authority.GetBoardMutationType(local, _selectedSlot);
                SelectionDna = DnaCaption(dna);
                ActiveDnaType = !injector && (BattleMutationState)_authority.GetBoardMutationState(local, _selectedSlot) == BattleMutationState.ACTIVE
                    ? dna : null;
                SelectionAction = HasPending ? "요청 처리 중" :
                    _timedOutUntil > Time.unscaledTime ? "응답 지연 · 결과 확인 필요" :
                    injector ? "유닛에 끌어 사용" :
                    _authority.IsBoardMutationSealed(local, _selectedSlot) ? "미해금 · 변이 잠금" : MergeHint(grade, partners, mythics);
            }
            else
            {
                SelectionAlienId = 0;
                SelectionDetail = SelectionAction = SelectionDna = "";
                ActiveDnaType = null;
            }
        }

        // Use the painted silhouette for height. Keep the pointer centred on the occupied tile,
        // even when weapons extend to one side. Other occupied rows stay accessible for merging.
        internal void MeasureSelection(int player, int slot, out Rect bounds, out float clearance)
        {
            bounds = default;
            clearance = 0;
            Camera camera = Camera.main;
            var unit = _view.UnitAt(player, slot);
            if (unit == null || camera == null) return;
            bounds = TileRect(camera, unit.position);
            bounds.yMax = BodyTop(unit, bounds);
            clearance = bounds.yMax;
            foreach (var view in _view.VisibleUnits)
            {
                if (view == null || view.transform == unit || !view.activeInHierarchy ||
                    !view.TryGetComponent(out FusionKidnapUnitDrag drag) || drag.PlayerSlot != player) continue;
                Rect other = TileRect(camera, view.transform.position);
                if (other.yMin <= bounds.yMin + other.height * .5f ||
                    Mathf.Abs(bounds.center.x - other.center.x) > other.width * 2.9f) continue;
                clearance = Mathf.Max(clearance, BodyTop(view.transform, other));
            }

            float BodyTop(Transform item, Rect tile)
            {
                if (!item.TryGetComponent(out BattleUnitArtView art) || !art.TryGetBodyBounds(out var body))
                    return tile.yMax;
                return Mathf.Clamp(ScreenRect(camera, body).yMax, tile.center.y, tile.yMax + tile.height);
            }
        }

        private static Rect TileRect(Camera camera, Vector3 root) =>
            ScreenRect(camera, new Bounds(root - Vector3.up * RootHeight, new Vector3(TileWidth, .01f, TileWidth)));

        private static Rect ScreenRect(Camera camera,Bounds bounds)
        {
            Vector2 min=new(float.MaxValue,float.MaxValue),max=new(float.MinValue,float.MinValue);
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
            {Vector3 p=camera.WorldToScreenPoint(bounds.center+Vector3.Scale(bounds.extents,new Vector3(x,y,z)));min=Vector2.Min(min,p);max=Vector2.Max(max,p);}
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }

        // One light per local board, independent of unit lifetime and render-only drag ghosts.
        // The floor is below the relief sprites, so the rear arc never crosses a unit's body.
        private sealed class SelectionLight : IDisposable
        {
            private readonly MeshRenderer _renderer;
            private readonly Mesh _plane;
            private readonly Material _material;
            private bool _hasDna;

            public SelectionLight(Transform parent)
            {
                const string resource = "Battle/Presentation/TileFocus";
                Shader shader = Resources.Load<Shader>(resource);
                if (shader == null || !shader.isSupported)
                {
                    Debug.LogWarning("Unavailable Battle selection shader at " + resource, parent);
                    return;
                }

                const float r = TileWidth * .5f;
                _plane = new Mesh
                {
                    name = "Tile focus floor",
                    vertices = new[] { new Vector3(-r,0,-r), new Vector3(r,0,-r), new Vector3(-r,0,r), new Vector3(r,0,r) },
                    uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                    triangles = new[] { 0,2,1, 2,3,1 }
                };
                _material = new Material(shader);
                var go = new GameObject("Selected tile light", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, true);
                go.GetComponent<MeshFilter>().sharedMesh = _plane;
                _renderer = go.GetComponent<MeshRenderer>();
                _renderer.sharedMaterial = _material;
                _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _renderer.receiveShadows = false;
                _renderer.enabled = false;
            }

            public void Show(Vector3 center, bool hasDna)
            {
                if (_renderer == null) return;
                _renderer.transform.position = center + Vector3.up * .01f;
                if (_hasDna != hasDna)
                {
                    _hasDna = hasDna;
                    _material.SetFloat("_AuraStrength", hasDna ? .28f : .8f);
                }
                _renderer.enabled = true;
            }

            public void Hide()
            {
                if (_renderer != null) _renderer.enabled = false;
            }

            public void Dispose()
            {
                if (_renderer != null) BattleSpriteGeometry.Release(_renderer.gameObject);
                BattleSpriteGeometry.Release(_plane);
                BattleSpriteGeometry.Release(_material);
            }
        }

        private sealed class Badge
        {
            private readonly BattleGradeFootlights _lights;
            private BattleUnitArtView _art;
            public uint LastDrawPass;
            private readonly UnitData _data;
            private readonly BattleHudGraphic _aura, _icon;
            private BattleHudGraphic _focus;

            public Badge(Transform parent, UnitData data, BattleGradeFootlights lights)
            {
                _data = data;
                _lights = lights;
                // Only devices without the world shader need the old canvas glow.
                if (lights == null) _aura = Indicator(parent, "Grade aura");
                // Keep the legacy badge object for showroom consumers. No letter or DNA label.
                _icon = Indicator(parent, "Grade badge");
                _icon.enabled = false;
            }

            private static BattleHudGraphic Indicator(Transform parent, string name)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(BattleHudGraphic));
                go.transform.SetParent(parent, false);
                var graphic = go.GetComponent<BattleHudGraphic>();
                graphic.raycastTarget = false;
                return graphic;
            }

            public void HideFocus()
            {
                if (_focus != null && _focus.gameObject.activeSelf) _focus.gameObject.SetActive(false);
            }

            public bool Draw(Camera camera, Vector3 root, byte grade, bool selected, bool partner, bool activeDna)
            {
                Vector3 foot = root - Vector3.up * RootHeight;
                Vector3 screen = camera.WorldToScreenPoint(foot);
                bool visible = screen.z > 0 && camera.pixelRect.Contains(screen);
                bool injector = grade > 4;
                if (_aura != null) _aura.gameObject.SetActive(visible && !injector);
                if (!visible)
                {
                    _icon.enabled = false;
                    HideFocus();
                    return false;
                }

                if (!injector && _lights != null)
                {
                    // The board root stays put during a drag. Only the render ghost and light travel.
                    if (_art == null && _data != null) _data.TryGetComponent(out _art);
                    if (_art != null && _art.isActiveAndEnabled && _art.IsArtworkActive)
                        _lights.Add(_art.Foot, root - _art.transform.position, grade);
                    else
                        _lights.Add(foot - Vector3.forward * .24f, Vector3.zero, grade);
                }
                // Ordinary resting units have no screen-space geometry to lay out.
                if (!activeDna && !selected && !partner && _aura == null)
                {
                    if (_icon.enabled) _icon.enabled = false;
                    HideFocus();
                    return false;
                }
                Rect tile = TileRect(camera, root);
                if (!injector && _aura != null)
                {
                    Place(_aura.rectTransform, tile);
                    _aura.SetGradeAura(GradeColor(grade));
                }
                // The board already normalizes the networked DNA into UnitData during reconciliation.
                // Never allocate a NetworkString copy per unit per frame.
                string dna = activeDna && !injector && _data != null ? _data.activeMutationType : null;
                _icon.enabled = _icon.SetMutationIcon(dna);
                if (_icon.enabled)
                {
                    float side = Mathf.Min(Mathf.Clamp(tile.width * .31f, 12f, 25f), tile.width * .36f);
                    Place(_icon.rectTransform, new Rect(tile.xMin, tile.yMax-side, side, side));
                }

                if (!selected && !partner)
                {
                    HideFocus();
                    return false;
                }
                if (_focus == null)
                {
                    _focus = Indicator(_icon.transform.parent, "Tile focus");
                    _focus.transform.SetAsFirstSibling();
                }
                Place(_focus.rectTransform, tile);
                _focus.SetTileFocus(partner, Time.unscaledTime);
                _focus.gameObject.SetActive(true);
                return selected && !injector;
            }

            public void Dispose()
            {
                _icon.enabled = false;
                HideFocus();
                BattleSpriteGeometry.Release(_icon.gameObject);
                if (_aura != null)
                {
                    _aura.enabled = false;
                    BattleSpriteGeometry.Release(_aura.gameObject);
                }
                if (_focus != null) BattleSpriteGeometry.Release(_focus.gameObject);
            }
            private static void Place(RectTransform rect,Rect value)
            {
                if(rect.anchorMin!=Vector2.zero||rect.anchorMax!=Vector2.zero||rect.pivot!=Vector2.zero)rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.zero;
                if(rect.anchoredPosition!=value.position)rect.anchoredPosition=value.position;
                if(rect.sizeDelta!=value.size)rect.sizeDelta=value.size;
            }
        }

        private sealed class RenderPreview : IDisposable
        {
            public readonly FusionKidnapUnitDrag Drag;
            public readonly int SourceSlot;
            public readonly uint Generation;
            public int TargetSlot=-1;
            public bool Pending;
            public float Deadline;
            public Vector3 Position {get;private set;}
            private readonly long _species;
            private readonly byte _grade;
            private readonly GameObject _ghost;
            private readonly BattleUnitArtView _art;
            private readonly BattleBoardDnaSprite _dnaArt;
            private readonly bool _usesDnaGhost;
            private readonly Renderer _legacy;
            private readonly MaterialPropertyBlock _original=new();
            private readonly Vector3 _origin;
            public bool IsStale=>Drag==null||Drag.GetComponent<UnitData>() is not UnitData data||data.specId!=_species||data.grade!=FusionKidnapBoardView.GradeNameForPresentation(_grade)
                || (_usesDnaGhost && (_dnaArt == null || !_dnaArt.ArtworkVisible));
            public RenderPreview(FusionKidnapUnitDrag drag,uint generation)
            {
                Drag=drag;Generation=generation;SourceSlot=drag.SlotIndex;_origin=drag.transform.position;Position=_origin;
                UnitData data=drag.GetComponent<UnitData>();_species=data==null?0:data.specId;_grade=GradeCode(data?.grade);
                _art=drag.GetComponent<BattleUnitArtView>();
                _dnaArt=drag.GetComponent<BattleBoardDnaSprite>();
                _ghost=_art==null?null:_art.CreateRenderGhost();
                if(_ghost!=null)_art.SetPreviewDim(.38f);
                else if (_dnaArt != null && _dnaArt.ArtworkVisible)
                {
                    _ghost = _dnaArt.CreateDragGhost();
                    _usesDnaGhost = _ghost != null;
                    if (_usesDnaGhost) _dnaArt.SetPreviewDim(.38f);
                }
                else
                {
                    MeshFilter source=drag.GetComponent<MeshFilter>();_legacy=drag.GetComponent<Renderer>();
                    if(source!=null&&_legacy!=null)
                    {
                        _ghost=new GameObject("Unit render-only drag preview",typeof(MeshFilter),typeof(MeshRenderer));
                        _ghost.GetComponent<MeshFilter>().sharedMesh=source.sharedMesh;
                        Renderer renderer=_ghost.GetComponent<Renderer>();renderer.sharedMaterials=_legacy.sharedMaterials;
                        _legacy.GetPropertyBlock(_original);renderer.SetPropertyBlock(_original);
                        var dim=new MaterialPropertyBlock();_legacy.GetPropertyBlock(dim);
                        dim.SetColor("_Color",Color.gray*.45f);dim.SetColor("_BaseColor",Color.gray*.45f);_legacy.SetPropertyBlock(dim);
                        _ghost.transform.SetPositionAndRotation(_origin,drag.transform.rotation);_ghost.transform.localScale=drag.transform.lossyScale;
                    }
                }
            }
            public void Move(Vector3 position){if(_ghost!=null)_ghost.transform.position+=position-Position;Position=position;}
            public void Dispose(){if(_art!=null)_art.SetPreviewDim(1);if(_dnaArt!=null)_dnaArt.SetPreviewDim(1);if(_legacy!=null&&!IsStale)_legacy.SetPropertyBlock(_original);if(_ghost!=null)_ghost.GetComponent<BattleRenderGhostLease>()?.ReleaseResources();BattleSpriteGeometry.Release(_ghost);}
            private static byte GradeCode(string grade)=>grade switch{"EPIC"=>1,"UNIQUE"=>2,"LEGEND"=>3,"MYTHIC"=>4,_=>0};
        }
    }
}
