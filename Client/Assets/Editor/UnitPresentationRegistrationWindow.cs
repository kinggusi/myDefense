#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using MyDefense.Battle.Balance;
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
        private string _message;
        private Vector2 _scroll;
        [MenuItem("MyDefense/Balance Lab/유닛 외형 등록")]
        public static void Open() => GetWindow<UnitPresentationRegistrationWindow>("유닛 외형 등록");
        private void OnEnable() => _catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.HelpBox("공식 유닛 ID를 직접 선택합니다. 그림·포즈만 등록하며 이름·등급·능력치·스킬은 변경하지 않습니다. 기존 예시 외형을 정식 유닛에 자동 배정하지 않습니다.", MessageType.Info);
            _id = EditorGUILayout.LongField("Canonical 유닛 ID", _id);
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
            EditorGUILayout.HelpBox("모든 포즈를 비우면 선택한 기존 연출의 그림으로 명시적 테스트 등록합니다. 새 그림은 4개 포즈가 모두 필요합니다. DarkBold 미제공 시 원본 모드만 지원합니다. 생성 후 Inspector에서 크기·발 위치·발사점·포즈 시간을 조절하세요.", MessageType.None);
            if (GUILayout.Button("검사 후 새 프로필 등록"))
            {
                try { Selection.activeObject = Register(_id, _key, _archetype, _catalog, _poses, _dark, _effects); _message = "등록 완료. 밸런스 실험실에서 해당 ID를 선택하세요."; }
                catch (Exception e) { _message = e.Message; }
            }
            if (_message != null) EditorGUILayout.HelpBox(_message, MessageType.Info);
            EditorGUILayout.EndScrollView();
        }
        public static UnitPresentationProfile Register(long id, string key, BattleUnitVisual archetype,
            BattleUnitArtCatalog catalog, Texture2D[] textures, Texture2D[] dark, Texture2D effects)
        {
            if (textures == null || textures.Length != 4 || dark == null || dark.Length != 4
                || !Enum.IsDefined(typeof(BattleUnitVisual), archetype)) throw new ArgumentException("포즈 배열 4개와 유효 연출 유형이 필요합니다.");
            if (!CanonicalBattleAlienIdProvider.TryCreate(out var ids, out string error) || !ids.Contains(id))
                throw new ArgumentException(error ?? "Canonical 데이터에 없는 유닛 ID입니다.");
            if (string.IsNullOrWhiteSpace(key) || key.Length > 64 || key.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || key.Contains("/") || key.Contains("\\") || key == "." || key == "..") throw new ArgumentException("표현 키를 파일명에 사용 가능한 1~64자로 입력하세요.");
            foreach (UnitPresentationProfile existing in Resources.LoadAll<UnitPresentationProfile>(UnitPresentationProfile.ResourceFolder))
                if (existing.alienSpecId == id || existing.presentationKey == key) throw new ArgumentException("이미 등록된 유닛 ID 또는 표현 키입니다. 기존 프로필을 수정하세요.");
            if (catalog == null) throw new ArgumentException("기본 Catalog가 필요합니다.");
            string folder = "Assets/Resources/" + UnitPresentationProfile.ResourceFolder;
            string path = folder + "/" + key + ".asset";
            if (AssetDatabase.LoadMainAssetAtPath(path) != null || File.Exists(path)) throw new ArgumentException("동일 파일이 이미 존재합니다.");
            var profile = CreateInstance<UnitPresentationProfile>();
            var importerBackups = new Dictionary<string, ImporterBackup>();
            try
            {
                profile.alienSpecId = id; profile.presentationKey = key; profile.animationArchetype = archetype; profile.fallbackCatalog = catalog;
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
                if (!profile.IsValid(false, out error, importerPreflight:true)) throw new ArgumentException(error);
                // No importer mutation happens until ID, paths, all poses/effects, catalog and profile pass validation.
                foreach (Texture2D texture in textures) CaptureImporter(texture, importerBackups);
                foreach (Texture2D texture in dark) CaptureImporter(texture, importerBackups);
                CaptureImporter(effects, importerBackups);
                for (int i = 0; i < 4 && any; i++) { ConfigureTexture(textures[i]); if (dark[i] != null) ConfigureTexture(dark[i]); }
                if (effects != null) ConfigureTexture(effects);
                if (!profile.IsValid(false, out error)) throw new ArgumentException(error);
                EnsureFolder(folder);
                AssetDatabase.CreateAsset(profile, path);
                AssetDatabase.SaveAssetIfDirty(profile);
                return profile;
            }
            catch
            {
                foreach (var backup in importerBackups)
                {
                    var importer = AssetImporter.GetAtPath(backup.Key) as TextureImporter;
                    if (importer == null) continue;
                    importer.SetTextureSettings(backup.Value.settings);
                    importer.SetPlatformTextureSettings(backup.Value.platform);
                    importer.SaveAndReimport();
                }
                if (!AssetDatabase.Contains(profile)) DestroyImmediate(profile); throw;
            }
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
