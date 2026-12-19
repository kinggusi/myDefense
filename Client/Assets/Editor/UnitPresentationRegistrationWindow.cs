#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using MyDefense.Battle.Balance.Canonical;
using MyDefense.Battle.Presentation;
using MyDefense.Battle.Showroom;
using UnityEditor;
using UnityEngine;

namespace MyDefenseGame.Editor.FeatureTesting
{
    public sealed class UnitPresentationRegistrationWindow : EditorWindow
    {
        private long _id;
        private string _key = "new-unit";
        private BattleUnitVisual _archetype;
        private BattleUnitArtCatalog _catalog;
        private readonly Texture2D[] _poses = new Texture2D[4];
        private readonly Texture2D[] _dark = new Texture2D[4];
        private Texture2D _effects;
        private Sprite _portrait;
        private bool _useInBattle;
        private Alien[] _options;
        private string[] _labels;
        private int _selected;
        private string _message;
        private Vector2 _scroll;
        [MenuItem("MyDefense/Balance Lab/유닛 외형 등록")]
        public static void Open() => GetWindow<UnitPresentationRegistrationWindow>("유닛 외형 등록");
        [Serializable] private sealed class Alien { public long alienId; public string grade; public string name; }
        [Serializable] private sealed class Aliens { public Alien[] items; }
        private static Alien[] ReadSpecies()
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
        private void OnEnable()
        {
            _catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
            try
            {
                _options = ReadSpecies();
                _labels = new string[_options.Length + 1];
                _labels[0] = "유닛 선택…";
                for (int i = 0; i < _options.Length; i++)
                    _labels[i+1] = $"{_options[i].alienId} · {_options[i].grade} · {_options[i].name}";
            }
            catch (Exception e) { _options = null; _message = e.Message; }
        }
        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.HelpBox("공식 유닛 ID를 직접 선택합니다. 그림·포즈만 등록하며 이름·등급·능력치·스킬은 변경하지 않습니다. 기존 예시 외형을 정식 유닛에 자동 배정하지 않습니다.", MessageType.Info);
            if (_options != null)
            {
                _selected = EditorGUILayout.Popup("공식 유닛", _selected, _labels);
                _id = _selected == 0 ? 0 : _options[_selected - 1].alienId;
            }
            _portrait = (Sprite)EditorGUILayout.ObjectField("로비 대표 그림 (선택)", _portrait, typeof(Sprite), false);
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
                }
                catch (Exception e) { _message = e.Message; }
            }
            if (_message != null) EditorGUILayout.HelpBox(_message, MessageType.Info);
            EditorGUILayout.EndScrollView();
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
            LobbyUnitPortraitCatalog lobby = null;
            LobbyUnitPortraitCatalog.Entry[] previous = null, next = null;
            if (portrait != null)
            {
                string portraitPath = AssetDatabase.GetAssetPath(portrait);
                if (!portraitPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) || !AssetDatabase.Contains(portrait))
                    throw new ArgumentException("프로젝트에 저장된 대표 Sprite를 선택하세요.");
                if (Array.Exists(textures, t => t != null && AssetDatabase.GetAssetPath(t) == portraitPath)
                    || Array.Exists(dark, t => t != null && AssetDatabase.GetAssetPath(t) == portraitPath)
                    || effects != null && AssetDatabase.GetAssetPath(effects) == portraitPath)
                    throw new ArgumentException("대표 Sprite와 전투용 시트는 구분해 주세요.");
                lobby = AssetDatabase.LoadAssetAtPath<LobbyUnitPortraitCatalog>(LobbyUnitPortraitAssetBuilder.CatalogPath);
                if (lobby == null || EditorUtility.IsDirty(lobby) || !AssetDatabase.IsOpenForEdit(lobby))
                    throw new InvalidOperationException("로비 그림 목록이 없거나 편집 중입니다. 저장 상태를 확인하세요.");
                previous = lobby.entries;
                next = WithPortrait(previous, id, species.grade, portrait);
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
}
#endif
