#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using MyDefense.Battle.Balance;
using MyDefense.Battle.Balance.Canonical;
using MyDefense.Battle.Combat;
using MyDefense.Battle.Presentation;
using MyDefense.Battle.Showroom;
using UnityEditor;
using UnityEngine;

namespace MyDefenseGame.Editor.FeatureTesting
{
    public sealed class UnitPresentationRegistrationWindow : EditorWindow
    {
        private long _id;
        private string _key;
        private BattleUnitVisual _archetype;
        private BattleUnitArtCatalog _catalog;
        private readonly Texture2D[] _poses = new Texture2D[4];
        private readonly Texture2D[] _dark = new Texture2D[4];
        private Texture2D _effects;
        private Sprite _portrait;
        private bool _useInBattle;
        private Alien[] _options;
        private string[] _labels;
        private UnitPresentationRegistry _profiles;
        private LobbyUnitPortraitCatalog _portraits;
        private CanonicalCompositeBattleBalanceProvider _balance;
        private int _selected;
        private string _message;
        private Vector2 _scroll;
        [MenuItem("MyDefense/Balance Lab/유닛 외형 등록")]
        public static void Open() => GetWindow<UnitPresentationRegistrationWindow>("유닛 외형 등록");
        [Serializable] internal sealed class Alien
        {
            public long alienId;
            public string grade, name;
            public float baseAttack, attackSpeed, attackRange;
        }
        [Serializable] private sealed class Aliens { public Alien[] items; }
        internal static Alien[] ReadSpecies()
        {
            var source = new StreamingAssetsCanonicalBalanceFileSource();
            if (!source.TryReadAllBytes("alien-spec.json", out var bytes))
                throw new InvalidOperationException("공식 유닛 목록을 찾을 수 없습니다.");
            var rows = JsonUtility.FromJson<Aliens>("{\"items\":" + Encoding.UTF8.GetString(bytes) + "}")?.items;
            var seen = new HashSet<long>();
            if (rows == null || rows.Length == 0 || Array.Exists(rows,
                    row => row == null || row.alienId <= 0 || !seen.Add(row.alienId) || string.IsNullOrWhiteSpace(row.grade)))
                throw new InvalidOperationException("공식 유닛 목록의 ID 또는 등급을 확인하세요.");
            return rows;
        }
        internal static CanonicalCompositeBattleBalanceProvider ReadBattleBalance() =>
            CanonicalBattleAlienIdProvider.TryCreate(out var ids, out _)
                ? CanonicalCompositeBattleBalanceProvider.LoadProduction(new ExistingMonsterPrefabRuntimeMapping(), ids)
                : null;
        private void OnEnable()
        {
            _catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
            RefreshCatalog();
        }
        private void RefreshCatalog()
        {
            try
            {
                _options = ReadSpecies();
                _profiles = UnitPresentationRegistry.Load();
                _portraits = Resources.Load<LobbyUnitPortraitCatalog>(LobbyUnitPortraitCatalog.ResourcePath);
                _balance = ReadBattleBalance();
                _selected = 1 + Array.FindIndex(_options, row => row.alienId == _id);
                _labels = new string[_options.Length + 1];
                _labels[0] = "유닛 선택…";
                for (int i = 0; i < _options.Length; i++)
                {
                    var row = _options[i];
                    string art = _profiles.TryGet(row.alienId, row.grade, out var p)
                        ? (p.useInBattle ? "실전" : "쇼룸") : BuiltIn(row.alienId) ? "기본 아트" : "공용 모델";
                    string portrait = _portraits != null && _portraits.Find(row.alienId, row.grade) != null ? "그림 있음" : "그림 없음";
                    _labels[i+1] = $"{row.alienId} · {row.grade} · {row.name}  [{art} · {portrait}]";
                }
            }
            catch (Exception e) { _options = null; _id = 0; _message = e.Message; }
        }
        private bool BuiltIn(long id) => _catalog != null && BattleUnitArtCatalog.TryGetCanonicalVisual(id, out var kind)
            && _catalog.Available(kind, false);

        internal static string SkillLabel(BattleBalanceCatalog catalog, long id, int slot)
        {
            if (BattleUnitSkillCast.TryLoad(catalog, id, slot, out var cast))
                return cast.Skill.SkillId == "SKILL_BASIC" ? "공통 기본 공격" : cast.Skill.SkillId;
            return slot == 1 && catalog != null && !catalog.AlienSkills.TryGet(id, slot, out _) ? "미지정" : "연결 확인 필요";
        }
        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.HelpBox("공식 유닛 ID를 직접 선택합니다. 그림·포즈만 등록하며 이름·등급·능력치·스킬은 변경하지 않습니다. 기존 예시 외형을 정식 유닛에 자동 배정하지 않습니다.", MessageType.Info);
            if (GUILayout.Button("등록 현황 새로고침")) { _message = null; RefreshCatalog(); }
            if (_options != null)
            {
                int choice = EditorGUILayout.Popup("공식 유닛", _selected, _labels);
                if (choice != _selected)
                {
                    _selected = choice;
                    _id = choice == 0 ? 0 : _options[choice - 1].alienId;
                    _key = _id == 0 ? "" : $"unit-{_id}";
                    _portrait = null;
                    _effects = null;
                    _useInBattle = false;
                    _message = null;
                    Array.Clear(_poses, 0, _poses.Length);
                    Array.Clear(_dark, 0, _dark.Length);
                }
                if (_selected > 0)
                {
                    var row = _options[_selected - 1];
                    EditorGUILayout.LabelField($"기본 공격력 {row.baseAttack}   ·   공격속도 {row.attackSpeed}   ·   사거리 {row.attackRange}");
                    if (_balance?.IsValid == true)
                        EditorGUILayout.HelpBox($"기본: {SkillLabel(_balance.Catalog, _id, 0)}\n특수: {SkillLabel(_balance.Catalog, _id, 1)}", MessageType.None);
                    else EditorGUILayout.HelpBox("전투 데이터 검증 실패 · 스킬 연결을 확인할 수 없습니다.", MessageType.Warning);
                    if (GUILayout.Button("이 유닛의 스킬·스탯 관리 열기"))
                        UnitCombatDraftWindow.OpenFor(_id);
                    using (new EditorGUI.DisabledScope(true))
                    {
                        _profiles.TryGet(_id, row.grade, out var profile);
                        EditorGUILayout.ObjectField("등록 프로필", profile, typeof(UnitPresentationProfile), false);
                        EditorGUILayout.ObjectField("현재 대표 그림", _portraits?.Find(_id, row.grade), typeof(Sprite), false);
                    }
                }
            }
            _portrait = (Sprite)EditorGUILayout.ObjectField("로비 대표 그림 (선택)", _portrait, typeof(Sprite), false);
            using (new EditorGUI.DisabledScope(_id <= 0 || _portrait == null || EditorApplication.isPlayingOrWillChangePlaymode))
            if (GUILayout.Button("대표 그림만 추가 · 기존 그림 유지"))
            {
                try
                {
                    RegisterPortrait(_id, _portrait);
                    _message = $"ID {_id}: 내 유닛 · 강화 · 상점 · 뽑기 대표 그림 연결 완료";
                    _portrait = null;
                    RefreshCatalog();
                }
                catch (Exception e) { _message = e.Message; }
            }
            _useInBattle = EditorGUILayout.Toggle("실전에도 연결", _useInBattle);
            _key = EditorGUILayout.TextField("고유 표현 키", _key);
            _archetype = (BattleUnitVisual)EditorGUILayout.EnumPopup("기존 연출 유형", _archetype);
            _catalog = (BattleUnitArtCatalog)EditorGUILayout.ObjectField("기본 효과/Shader", _catalog, typeof(BattleUnitArtCatalog), false);
            string[] names = { "대기 (Views)", "공격 준비 (Windup)", "공격 (Attack)", "복귀 (Recover)" };
            EditorGUILayout.LabelField("각 PNG: 정면 / 측면 / 후면, 가로 3칸, 투명 배경");
            for (int i = 0; i < 4; i++)
            {
                _poses[i] = (Texture2D)EditorGUILayout.ObjectField(names[i], _poses[i], typeof(Texture2D), false);
                _dark[i] = (Texture2D)EditorGUILayout.ObjectField("DarkBold (선택)", _dark[i], typeof(Texture2D), false);
            }
            _effects = (Texture2D)EditorGUILayout.ObjectField("효과 6칸 (선택)", _effects, typeof(Texture2D), false);
            EditorGUILayout.HelpBox("기존 그림은 등록 없이 밸런스 쇼룸 > 미등록 외형 미리보기에서 확인하세요. 새 포즈 4장을 등록한 뒤에도 Inspector > Use In Battle에서 실전 적용할 수 있습니다. 대표 그림은 내 유닛·강화·상점에서 공유하며 기존 그림은 덮어쓰지 않습니다.", MessageType.None);
            using (new EditorGUI.DisabledScope(_options == null || _id <= 0 ||
                Array.Exists(_poses, t => t == null) || EditorApplication.isPlayingOrWillChangePlaymode))
            if (GUILayout.Button("검사 후 새 프로필 등록"))
            {
                try
                {
                    Selection.activeObject = Register(_id, _key, _archetype, _catalog, _poses, _dark, _effects, _portrait, _useInBattle);
                    _message = $"ID {_id}: 쇼룸" + (_useInBattle ? " · 실전" : " (실전 미연결)") + (_portrait != null ? " · 로비 그림" : "") + " 등록 완료";
                    RefreshCatalog();
                }
                catch (Exception e) { _message = e.Message; }
            }
            if (_message != null) EditorGUILayout.HelpBox(_message, MessageType.Info);
            EditorGUILayout.EndScrollView();
        }
        private static LobbyUnitPortraitCatalog PortraitCatalog(Sprite portrait)
        {
            if (portrait == null || !AssetDatabase.Contains(portrait)
                || !AssetDatabase.GetAssetPath(portrait).StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("프로젝트에 저장된 대표 Sprite를 선택하세요.");
            string portraitPath = AssetDatabase.GetAssetPath(portrait);
            foreach (var registered in Resources.LoadAll<UnitPresentationProfile>(UnitPresentationProfile.ResourceFolder))
            {
                string path = AssetDatabase.GetAssetPath(registered);
                if (Array.IndexOf(AssetDatabase.GetDependencies(path, false), portraitPath) >= 0)
                    throw new ArgumentException("이미 전투 시트로 사용 중인 PNG입니다. 별도 대표 그림을 선택하세요.");
            }
            var lobby = AssetDatabase.LoadAssetAtPath<LobbyUnitPortraitCatalog>(LobbyUnitPortraitAssetBuilder.CatalogPath);
            if (lobby == null || EditorUtility.IsDirty(lobby) || !AssetDatabase.IsOpenForEdit(lobby))
                throw new InvalidOperationException("로비 그림 목록이 없거나 편집 중입니다. 저장 상태를 확인하세요.");
            return lobby;
        }

        internal static void RegisterPortrait(long id, Sprite portrait)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Play Mode를 종료한 뒤 등록하세요.");
            var species = Array.Find(ReadSpecies(), row => row.alienId == id)
                ?? throw new ArgumentException("공식 데이터에 없는 유닛 ID입니다.");
            var lobby = PortraitCatalog(portrait);
            var previous = lobby.entries;
            var next = WithPortrait(previous, id, species.grade, portrait);
            if (next == previous) return;
            Undo.RecordObject(lobby, "유닛 대표 그림 추가");
            try
            {
                lobby.entries = next;
                EditorUtility.SetDirty(lobby);
                AssetDatabase.SaveAssetIfDirty(lobby);
                if (EditorUtility.IsDirty(lobby)) throw new IOException("로비 그림을 저장하지 못했습니다.");
            }
            catch
            {
                lobby.entries = previous;
                EditorUtility.SetDirty(lobby);
                AssetDatabase.SaveAssetIfDirty(lobby);
                throw;
            }
        }

        public static UnitPresentationProfile Register(long id, string key, BattleUnitVisual archetype,
            BattleUnitArtCatalog catalog, Texture2D[] textures, Texture2D[] dark, Texture2D effects,
            Sprite portrait = null, bool useInBattle = false)
            => RegisterCore(id, key, archetype, catalog, textures, dark, effects, portrait, useInBattle,
                "Assets/Resources/" + UnitPresentationProfile.ResourceFolder,
                Resources.LoadAll<UnitPresentationProfile>(UnitPresentationProfile.ResourceFolder));

        // Deliberately outside Resources: fixtures never compete with an artist's live ID or key.
        internal const string FixtureFolder = "Assets/__BalanceLabRegistrationFixture";
        internal static UnitPresentationProfile RegisterFixture(long id, string key, BattleUnitVisual archetype,
            BattleUnitArtCatalog catalog, Texture2D[] textures, Texture2D[] dark, Texture2D effects, bool useInBattle = false)
        {
            var profiles = new List<UnitPresentationProfile>();
            if (AssetDatabase.IsValidFolder(FixtureFolder))
                foreach (string guid in AssetDatabase.FindAssets("t:UnitPresentationProfile", new[] { FixtureFolder }))
                    profiles.Add(AssetDatabase.LoadAssetAtPath<UnitPresentationProfile>(AssetDatabase.GUIDToAssetPath(guid)));
            return RegisterCore(id, key, archetype, catalog, textures, dark, effects, null, useInBattle,
                FixtureFolder, profiles);
        }

        private static UnitPresentationProfile RegisterCore(long id, string key, BattleUnitVisual archetype,
            BattleUnitArtCatalog catalog, Texture2D[] textures, Texture2D[] dark, Texture2D effects,
            Sprite portrait, bool useInBattle, string folder, IEnumerable<UnitPresentationProfile> profiles)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Play Mode를 종료한 뒤 등록하세요.");
            if (textures == null || textures.Length != 4 || dark == null || dark.Length != 4
                || !Enum.IsDefined(typeof(BattleUnitVisual), archetype)) throw new ArgumentException("포즈 배열 4개와 유효 연출 유형이 필요합니다.");
            var species = Array.Find(ReadSpecies(), row => row.alienId == id);
            if (species == null) throw new ArgumentException("공식 데이터에 없는 유닛 ID입니다.");
            if (useInBattle && Array.Exists(textures, texture => texture == null))
                throw new ArgumentException("실전 등록은 원본 포즈 4장이 필요합니다. 기존 예시는 쇼룸에서만 사용하세요.");
            if (string.IsNullOrWhiteSpace(key) || key.Length > 64 || key.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || key.Contains("/") || key.Contains("\\") || key == "." || key == "..") throw new ArgumentException("표현 키를 파일명에 사용 가능한 1~64자로 입력하세요.");
            foreach (UnitPresentationProfile existing in profiles)
                if (existing != null && (existing.alienSpecId == id || string.Equals(existing.presentationKey, key, StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException("이미 등록된 유닛 ID 또는 표현 키입니다. 기존 프로필을 수정하세요.");
            if (catalog == null) throw new ArgumentException("기본 Catalog가 필요합니다.");
            string path = folder + "/" + key + ".asset";
            if (AssetDatabase.LoadMainAssetAtPath(path) != null || File.Exists(path)) throw new ArgumentException("동일 파일이 이미 존재합니다.");
            var existingLobby = AssetDatabase.LoadAssetAtPath<LobbyUnitPortraitCatalog>(LobbyUnitPortraitAssetBuilder.CatalogPath);
            CheckPortraitSeparation(existingLobby?.entries, textures, dark, effects);
            LobbyUnitPortraitCatalog lobby = null;
            LobbyUnitPortraitCatalog.Entry[] previous = null, next = null;
            if (portrait != null)
            {
                lobby = PortraitCatalog(portrait);
                previous = lobby.entries;
                next = WithPortrait(previous, id, species.grade, portrait);
                CheckPortraitSeparation(next, textures, dark, effects);
            }
            var profile = CreateInstance<UnitPresentationProfile>();
            var importerBackups = new Dictionary<string, ImporterBackup>();
            try
            {
                profile.alienSpecId = id; profile.presentationKey = key; profile.animationArchetype = archetype; profile.fallbackCatalog = catalog;
                profile.registeredGrade = species.grade;
                profile.useInBattle = useInBattle;
                profile.ApplyArchetypeDefaults();
                bool any = Array.Exists(textures, t => t != null);
                if (!any && Array.Exists(dark, t => t != null)) throw new ArgumentException("DarkBold만 등록할 수 없습니다. 원본 포즈 4개가 필요합니다.");
                // Validate every input before changing any importer or creating an asset.
                if (any && Array.Exists(textures, t => t == null)) throw new ArgumentException("4개 포즈를 모두 제공하세요.");
                for (int i = 0; i < 4 && any; i++)
                {
                    Texture2D raw = ReadPng(textures[i]); Texture2D variant = null;
                    try
                    {
                        variant = dark[i] == null ? null : ReadPng(dark[i]);
                        if (raw.width % 3 != 0 || raw.width > 4096 || raw.height > 4096) throw new ArgumentException("포즈 PNG는 최대4096px, 너비3배수여야 합니다.");
                        RectInt[] bounds = BattleShowroomTileAtlas.FindAlphaFrames(raw.GetPixels32(), raw.width, raw.height);
                        if (bounds.Length != 3 || Array.Exists(bounds, r => r.width <= 0 || r.height <= 0)) throw new ArgumentException("포즈의 세 방향 모두 그림이 있어야 합니다.");
                        if (variant != null && !BattleShowroomSceneBuilder.ValidateVisualVariant(raw, variant, out _)) throw new ArgumentException("DarkBold 크기/알파가 다릅니다.");
                    }
                    finally { DestroyImmediate(raw); if (variant != null) DestroyImmediate(variant); }
                }
                if (effects != null)
                {
                    Texture2D raw = ReadPng(effects);
                    try { if (raw.width > 4096 || raw.height > 4096) throw new ArgumentException("효과 PNG 최대4096px");
                        RectInt[] frames = BattleShowroomEffectAtlas.FindFrames(raw.GetPixels32(), raw.width, raw.height);
                        if (frames.Length != 6 || Array.Exists(frames, r => r.width <= 0 || r.height <= 0)) throw new ArgumentException("효과 여섯 칸 모두 그림이 필요합니다."); }
                    finally { DestroyImmediate(raw); }
                }
                if (any)
                {
                    var poses = new BattleDirectionArt[4];
                    for (int i = 0; i < 4; i++)
                    {
                        if (textures[i] == null) throw new ArgumentException("4개 포즈를 모두 제공하세요.");
                        Texture2D raw = ReadPng(textures[i]);
                        Texture2D rawDark = null;
                        try
                        {
                            rawDark = dark[i] == null ? null : ReadPng(dark[i]);
                            if (raw.width % 3 != 0) throw new ArgumentException("포즈 PNG 너비는 3의 배수여야 합니다.");
                            if (rawDark != null && !BattleShowroomSceneBuilder.ValidateVisualVariant(raw, rawDark, out _))
                                throw new ArgumentException("DarkBold는 원본과 같은 크기·알파가 필요합니다.");
                            Color32[] pixels = raw.GetPixels32();
                            RectInt[] frames = BattleShowroomTileAtlas.FindAlphaFrames(pixels, raw.width, raw.height);
                            poses[i] = new BattleDirectionArt(textures[i], dark[i],
                                frames, BattleShowroomTileAtlas.FindFootPivots(pixels, raw.width, frames));
                        }
                        finally { DestroyImmediate(raw); if (rawDark != null) DestroyImmediate(rawDark); }
                    }
                    profile.body = new BattleUnitPoseArt(poses);
                    profile.useCustomBody = true;
                }
                if (effects != null)
                {
                    Texture2D raw = ReadPng(effects);
                    try { profile.effects = new BattleEffectArt(effects, BattleShowroomEffectAtlas.FindFrames(raw.GetPixels32(), raw.width, raw.height)); }
                    finally { DestroyImmediate(raw); }
                    profile.useCustomEffects = true;
                }
                // Source PNG dimensions/alpha were checked above. Imported texture dimensions may still be scaled.
                if (!profile.IsValid(false, out string error, importerPreflight:true)) throw new ArgumentException(error);
                // No importer mutation happens until ID, paths, all poses/effects, catalog and profile pass validation.
                foreach (Texture2D texture in textures) CaptureImporter(texture, importerBackups);
                foreach (Texture2D texture in dark) CaptureImporter(texture, importerBackups);
                CaptureImporter(effects, importerBackups);
                for (int i = 0; i < 4 && any; i++) { ConfigureTexture(textures[i]); if (dark[i] != null) ConfigureTexture(dark[i]); }
                if (effects != null) ConfigureTexture(effects);
                if (!profile.IsValid(false, out error)) throw new ArgumentException(error);
                EnsureFolder(folder);
                AssetDatabase.CreateAsset(profile, path);
                if (!AssetDatabase.Contains(profile)) throw new IOException("프로필을 저장하지 못했습니다.");
                AssetDatabase.SaveAssetIfDirty(profile);
                if (lobby != null && next != previous)
                {
                    lobby.entries = next;
                    EditorUtility.SetDirty(lobby);
                    AssetDatabase.SaveAssetIfDirty(lobby);
                    if (EditorUtility.IsDirty(lobby)) throw new IOException("로비 그림을 저장하지 못했습니다.");
                }
                return profile;
            }
            catch
            {
                if (lobby != null && next != previous && lobby.entries == next)
                {
                    lobby.entries = previous;
                    EditorUtility.SetDirty(lobby);
                    AssetDatabase.SaveAssetIfDirty(lobby);
                }
                if (profile != null && AssetDatabase.GetAssetPath(profile) == path)
                    AssetDatabase.DeleteAsset(path);
                foreach (var backup in importerBackups)
                {
                    var importer = AssetImporter.GetAtPath(backup.Key) as TextureImporter;
                    if (importer == null) continue;
                    importer.SetTextureSettings(backup.Value.settings);
                    importer.SetPlatformTextureSettings(backup.Value.platform);
                    importer.SaveAndReimport();
                }
                if (profile != null && !AssetDatabase.Contains(profile)) DestroyImmediate(profile);
                throw;
            }
        }
        internal static void CheckPortraitSeparation(LobbyUnitPortraitCatalog.Entry[] entries,
            Texture2D[] poses, Texture2D[] dark, Texture2D effects)
        {
            if (entries == null) return;
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in entries)
                if (entry?.sprite != null) paths.Add(AssetDatabase.GetAssetPath(entry.sprite));
            bool InUse(Texture2D t) => t != null && paths.Contains(AssetDatabase.GetAssetPath(t));
            if (Array.Exists(poses, InUse) || Array.Exists(dark, InUse) || InUse(effects))
                throw new ArgumentException("대표 Sprite와 전투용 시트는 구분해 주세요.");
        }

        internal static LobbyUnitPortraitCatalog.Entry[] WithPortrait(LobbyUnitPortraitCatalog.Entry[] entries,
            long id, string grade, Sprite portrait)
        {
            entries ??= Array.Empty<LobbyUnitPortraitCatalog.Entry>();
            foreach (var existing in entries)
            {
                if (existing == null || existing.alienId != id) continue;
                if (existing.sprite == portrait && existing.grade == grade) return entries;
                throw new ArgumentException($"ID {id}에 이미 로비 그림이 있습니다. 기존 그림을 유지하려면 대표 그림을 비워 주세요.");
            }
            var result = new LobbyUnitPortraitCatalog.Entry[entries.Length + 1];
            Array.Copy(entries, result, entries.Length);
            result[entries.Length] = new LobbyUnitPortraitCatalog.Entry { alienId = id, grade = grade, sprite = portrait };
            return result;
        }
        private sealed class ImporterBackup
        {
            public TextureImporterSettings settings;
            public TextureImporterPlatformSettings platform;
        }
        private static void CaptureImporter(Texture2D texture, Dictionary<string,ImporterBackup> backups)
        {
            if (texture == null) return;
            string path = AssetDatabase.GetAssetPath(texture);
            if (!backups.ContainsKey(path))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
                backups.Add(path, new ImporterBackup { settings = settings, platform = importer.GetDefaultPlatformTextureSettings() });
            }
        }
        private static Texture2D ReadPng(Texture2D asset)
        {
            string path = AssetDatabase.GetAssetPath(asset);
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) || !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("프로젝트 Assets 안의 PNG를 선택하세요.");
            var raw = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!raw.LoadImage(File.ReadAllBytes(path))) { DestroyImmediate(raw); throw new ArgumentException("PNG 읽기 실패: " + path); }
            return raw;
        }
        private static Texture2D ConfigureTexture(Texture2D texture)
        {
            string path = AssetDatabase.GetAssetPath(texture);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.npotScale = TextureImporterNPOTScale.None; importer.maxTextureSize = 4096;
            importer.alphaIsTransparency = true; importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp; importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        internal static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/'); string at = parts[0];
            for (int i = 1; i < parts.Length; i++) { string next = at + "/" + parts[i]; if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(at, parts[i]); at = next; }
        }
    }

    public sealed class UnitCombatDraftWindow : EditorWindow
    {
        [Serializable] internal sealed class Draft
        {
            public int version = 1;
            public long id;
            public float damage, attackRate, range;
            public string basic, active;
            // Existing v1 drafts have neither field and keep their official skill selection.
            public bool custom;
            public ShowroomSkillRecipe recipe;
        }

        // Persist IDs, never display indices: reordering the official sheets must not change a draft.
        [SerializeField] private Draft _draft;
        private UnitPresentationRegistrationWindow.Alien[] _species;
        private BattleBalanceCatalog _catalog;
        private string[] _labels, _basicIds, _activeIds;
        private int _index;
        private string _message;
        private Vector2 _scroll;
        private string LocalKey => $"MyDefense.UnitDraft.{Application.dataPath}.{_species[_index].alienId}";

        [MenuItem("MyDefense/Balance Lab/유닛 스킬·스탯 관리")]
        public static void Open() => GetWindow<UnitCombatDraftWindow>("유닛 스킬·스탯 관리");
        internal static void OpenFor(long id)
        {
            var window = GetWindow<UnitCombatDraftWindow>("유닛 스킬·스탯 관리");
            if (window._draft?.id != id) window.Refresh(id);
        }

        private void OnEnable() => Refresh(_draft?.id ?? 0);
        private void Refresh(long id)
        {
            minSize = new Vector2(380, 340);
            _message = null;
            try
            {
                _species = UnitPresentationRegistrationWindow.ReadSpecies();
                var provider = UnitPresentationRegistrationWindow.ReadBattleBalance();
                if (provider?.IsValid != true) throw new InvalidOperationException("공식 전투 데이터를 확인하세요.");
                _catalog = provider.Catalog;
                _labels = Array.ConvertAll(_species, row => $"{row.alienId} · {row.grade} · {row.name}");
                _basicIds = SkillIds(0);
                _activeIds = SkillIds(1);
                _index = id == 0 ? 0 : Array.FindIndex(_species, row => row.alienId == id);
                if (_index < 0) throw new InvalidOperationException($"ID {id}는 현재 공식 목록에 없습니다.");
                if (_draft == null || _draft.id != id) Restore();
                else if (!TryResolve(_draft, id, _catalog, out _, out _, out var error))
                {
                    Restore();
                    _message = error + " 원본을 표시합니다.";
                }
            }
            catch (Exception e) { _species = null; _message = e.Message; }
        }

        private string[] SkillIds(int slot)
        {
            var ids = new List<string>();
            if (slot == 1) ids.Add("");
            foreach (var row in _species)
                if (BattleUnitSkillCast.TryLoad(_catalog, row.alienId, slot, out var cast)
                    && !ids.Contains(cast.Skill.SkillId)) ids.Add(cast.Skill.SkillId);
            return ids.ToArray();
        }

        private void Restore()
        {
            var row = _species[_index];
            _draft = new Draft
            {
                id = row.alienId, damage = row.baseAttack, attackRate = row.attackSpeed, range = row.attackRange,
                basic = BattleUnitSkillCast.TryLoad(_catalog, row.alienId, 0, out var b) ? b.Skill.SkillId : "",
                active = BattleUnitSkillCast.TryLoad(_catalog, row.alienId, 1, out var a) ? a.Skill.SkillId : ""
            };
            _message = null;
        }

        internal static bool TryResolve(Draft draft, long expectedId, BattleBalanceCatalog catalog,
            out BattleUnitSkillCast basic, out BattleUnitSkillCast active, out string error)
        {
            basic = active = null;
            error = "초안 버전 또는 대상 유닛 ID가 다릅니다.";
            if (draft == null || draft.version != 1 || draft.id != expectedId || catalog == null) return false;
            var settings = new BattleBalanceShowroomSettings
                { spawnId = draft.id, damage = draft.damage, attackRate = draft.attackRate, range = draft.range };
            if (!settings.Validate(out error)) return false;
            var rows = UnitPresentationRegistrationWindow.ReadSpecies();
            error = "공식 유닛 또는 스킬 연결이 올바르지 않습니다.";
            if (!Array.Exists(rows, row => row.alienId == expectedId)) return false;
            BattleUnitSkillCast Find(string skill, int slot)
            {
                foreach (var row in rows)
                    if (BattleUnitSkillCast.TryLoad(catalog, row.alienId, slot, out var cast)
                        && cast.Skill.SkillId == skill) return cast;
                return null;
            }
            bool hasActive = !draft.custom && draft.active != "";
            var a = hasActive ? Find(draft.active, 1) : null;
            var b = Find(draft.basic, 0);
            if (b == null || (hasActive && a == null)) return false;
            if (draft.custom)
            {
                error = "직접 제작한 특수기 정보가 없습니다.";
                if (draft.recipe == null || !draft.recipe.Validate(out error)) return false;
            }
            basic = b;
            active = a;
            error = null;
            return true;
        }

        private void OnGUI()
        {
            using var scroll = new EditorGUILayout.ScrollViewScope(_scroll);
            _scroll = scroll.scrollPosition;
            if (GUILayout.Button("공식 목록 새로고침")) Refresh(_species == null ? 0 : _draft.id);
            if (_species == null) { EditorGUILayout.HelpBox(_message, MessageType.Error); return; }
            int index = EditorGUILayout.Popup("공식 유닛", _index, _labels);
            if (index != _index) { _index = index; Restore(); GUI.FocusControl(null); }
            var row = _species[_index];
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("공식 원본  ·  읽기 전용", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox($"공격력 {row.baseAttack}   /   초당 공격 {row.attackSpeed}   /   기본 사거리 {row.attackRange}\n" +
                $"기본: {UnitPresentationRegistrationWindow.SkillLabel(_catalog, row.alienId, 0)}\n" +
                $"특수: {UnitPresentationRegistrationWindow.SkillLabel(_catalog, row.alienId, 1)}", MessageType.None);
            EditorGUILayout.LabelField("자유 실험용 초안", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            _draft.damage = EditorGUILayout.FloatField("공격력", _draft.damage);
            _draft.attackRate = EditorGUILayout.FloatField("초당 공격", _draft.attackRate);
            _draft.range = EditorGUILayout.FloatField("기본 사거리", _draft.range);
            DrawSkill("기본 공격", ref _draft.basic, _basicIds);
            _draft.custom = EditorGUILayout.ToggleLeft("특수기 직접 제작  ·  기존 특수기 대체", _draft.custom, EditorStyles.boldLabel);
            if (_draft.custom) DrawRecipe();
            else DrawSkill("특수 스킬", ref _draft.active, _activeIds);
            if (EditorGUI.EndChangeCheck()) _message = null;
            if (!_draft.custom && _draft.active != "" && _catalog.Skills.TryGet(_draft.active, out var skill))
                EditorGUILayout.HelpBox($"특수 사거리 {skill.CastRange}   ·   쿨타임 {skill.CooldownSeconds}초   ·   최대 {skill.MaxTargetCount}대상", MessageType.None);
            EditorGUILayout.HelpBox("선택을 바꾸기 전 저장하세요. 이 PC의 프로젝트·유닛별로 초안 한 개를 보관합니다. 원본 복귀는 편집 값만 되돌립니다.", MessageType.None);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("초안 저장")) Run(save:true);
                using (new EditorGUI.DisabledScope(!EditorPrefs.HasKey(LocalKey)))
                    if (GUILayout.Button("불러오기")) Run(load:true);
                if (GUILayout.Button("원본 복귀")) Restore();
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("밸런스 쇼룸  ·  Play 모드", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("실전형 쇼룸 → 자유 실험 → Lv.1 또는 서버 조회 후 새 세션 준비. 배치 전에 한 번만 적용하세요. 선택한 보드·빈칸·DNA로 1개를 배치하며 양쪽의 같은 ID에 적용됩니다. 새 세션에서 해제되고 정식 데이터는 바뀌지 않습니다.", MessageType.Info);
            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
                if (GUILayout.Button("쇼룸에 초안 적용 + 1개 배치", GUILayout.Height(30))) Run();
            if (_message != null) EditorGUILayout.HelpBox(_message, MessageType.None);
        }

        private void DrawRecipe()
        {
            using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            EditorGUILayout.LabelField("예제 선택 시 아래 특수기 설정만 교체됩니다.", EditorStyles.miniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("맹독 폭발"))
                    _draft.recipe = new ShowroomSkillRecipe
                    {
                        damageMultiplier = 2, cooldown = 5, range = 5, targets = 1, bossFirst = true,
                        splash = true, splashRadius = 2, splashMultiplier = .5f,
                        poison = true, poisonMultiplier = .25f, poisonTicks = 4, poisonInterval = 1
                    };
                if (GUILayout.Button("서리 번개"))
                    _draft.recipe = new ShowroomSkillRecipe
                    {
                        damageMultiplier = 1.5f, cooldown = 6, range = 6, targets = 2,
                        freeze = true, slowPercent = 60, freezeSeconds = 2,
                        chain = true, chainRadius = 3, chainMultiplier = .7f, chainJumps = 3
                    };
            }
            var r = _draft.recipe ??= new ShowroomSkillRecipe();
            r.damageMultiplier = EditorGUILayout.FloatField("직격 (공격력 ×)", r.damageMultiplier);
            r.cooldown = EditorGUILayout.FloatField("재사용 시간 (초)", r.cooldown);
            r.range = EditorGUILayout.FloatField("특수 사거리", r.range);
            r.targets = EditorGUILayout.IntSlider("다중 발사 (대상 수)", r.targets, 1, 5);
            r.bossFirst = EditorGUILayout.ToggleLeft("보스 우선 조준", r.bossFirst);
            EditorGUILayout.Space();
            r.splash = EditorGUILayout.ToggleLeft("광역 피해", r.splash, EditorStyles.boldLabel);
            if (r.splash)
            {
                r.splashRadius = EditorGUILayout.FloatField("폭발 반경", r.splashRadius);
                r.splashMultiplier = EditorGUILayout.FloatField("피해 (직격 ×)", r.splashMultiplier);
            }
            r.poison = EditorGUILayout.ToggleLeft("중독  ·  직접 맞은 적", r.poison, EditorStyles.boldLabel);
            if (r.poison)
            {
                r.poisonMultiplier = EditorGUILayout.FloatField("회당 피해 (직격 ×)", r.poisonMultiplier);
                r.poisonInterval = EditorGUILayout.FloatField("피해 간격 (초)", r.poisonInterval);
                r.poisonTicks = EditorGUILayout.IntSlider("피해 횟수", r.poisonTicks, 1, 20);
            }
            r.freeze = EditorGUILayout.ToggleLeft("빙결  ·  직접 맞은 적의 이동 감속", r.freeze, EditorStyles.boldLabel);
            if (r.freeze)
            {
                r.slowPercent = EditorGUILayout.Slider("감속률 (%)", r.slowPercent, 1, 99);
                r.freezeSeconds = EditorGUILayout.FloatField("지속 시간 (초)", r.freezeSeconds);
            }
            r.chain = EditorGUILayout.ToggleLeft("연쇄 번개  ·  새로운 적에게 전이", r.chain, EditorStyles.boldLabel);
            if (r.chain)
            {
                r.chainRadius = EditorGUILayout.FloatField("전이 반경", r.chainRadius);
                r.chainMultiplier = EditorGUILayout.FloatField("피해 (직전 피해 ×)", r.chainMultiplier);
                r.chainJumps = EditorGUILayout.IntSlider("추가 대상 수", r.chainJumps, 1, 5);
                if (r.splash) EditorGUILayout.HelpBox("같은 투사체의 광역 피해를 받은 적은 연쇄에서 제외됩니다.", MessageType.None);
            }
            if (!r.Validate(out var error)) EditorGUILayout.HelpBox(error, MessageType.Warning);
            else
                EditorGUILayout.HelpBox($"{r.cooldown:0.##}초마다 사거리 {r.range:0.##} 안의 서로 다른 적 최대 {r.targets}명에게 공격력의 {r.damageMultiplier * 100:0.##}%씩 발사"
                    + (r.splash ? " · 광역" : "") + (r.poison ? $" · 중독 {r.poisonTicks}회" : "")
                    + (r.freeze ? $" · {r.slowPercent:0.#}% 감속" : "") + (r.chain ? $" · 최대 {r.chainJumps}회 연쇄" : ""), MessageType.Info);
        }

        private static void DrawSkill(string label, ref string value, string[] ids)
        {
            int index = EditorGUILayout.Popup(label, Array.IndexOf(ids, value),
                Array.ConvertAll(ids, id => id == "" ? "없음" : id == "SKILL_BASIC" ? "공통 기본 공격" : id));
            if (index >= 0) value = ids[index];
        }

        private void Run(bool save = false, bool load = false)
        {
            try
            {
                var candidate = load ? JsonUtility.FromJson<Draft>(EditorPrefs.GetString(LocalKey)) : _draft;
                if (!TryResolve(candidate, _species[_index].alienId, _catalog, out var basic, out var active, out _message)) return;
                if (load) { _draft = candidate; _message = "로컬 초안을 불러왔습니다."; }
                else if (save)
                {
                    EditorPrefs.SetString(LocalKey, JsonUtility.ToJson(candidate));
                    _message = "로컬 초안을 저장했습니다.";
                }
                else
                {
                    var showroom = UnityEngine.Object.FindFirstObjectByType<BattleBalanceShowroom>();
                    if (showroom == null) _message = "밸런스 쇼룸을 자유 실험으로 실행하세요.";
                    else if (showroom.TryApplyUnitDraft(candidate.id, candidate.damage, candidate.attackRate, candidate.range,
                        basic, active, out _message, candidate.custom ? candidate.recipe : null))
                        _message = $"ID {candidate.id} 배치 완료. 쇼룸에서 적을 소환하세요.";
                }
            }
            catch (Exception e) { _message = "초안 처리 실패: " + e.Message; }
        }
    }
}
#endif
