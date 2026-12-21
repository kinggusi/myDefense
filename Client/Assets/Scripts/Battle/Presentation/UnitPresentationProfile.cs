using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Cosmetic registration only. Does not define skills, grade or combat statistics.</summary>
    [CreateAssetMenu(menuName = "MyDefense/Battle/Unit Presentation Profile")]
    public sealed class UnitPresentationProfile : ScriptableObject
    {
        public const string ResourceFolder = "Battle/UnitProfiles";
        public long alienSpecId;
        public string presentationKey;
        // A template registered for local comparison must never become a live skin by accident.
        [HideInInspector] public string registeredGrade;
        [Tooltip("등록한 종·등급이 실제 유닛과 일치할 때만 전투에서 표시합니다.")]
        public bool useInBattle;
        public BattleUnitVisual animationArchetype;
        public BattleUnitArtCatalog fallbackCatalog;
        public BattleUnitPoseArt body;
        public BattleEffectArt effects;
        public bool useCustomBody;
        public bool useCustomEffects;
        [Min(.05f)] public float worldHeight = 1.44f;
        public Vector3 footOffset = new(0f, -.735f, 0f);
        public Vector3 frontMuzzle = new(.08f, .864f, -.104f);
        public Vector3 sideMuzzle = new(.08f, .864f, -.104f);
        public Vector3 rearMuzzle = new(.08f, .864f, .104f);
        [Min(.001f)] public float windupSeconds = .045f;
        [Min(.001f)] public float attackSeconds = .095f;
        [Min(.001f)] public float recoverSeconds = .18f;
        public BattleUnitPoseArt Body => useCustomBody ? body : fallbackCatalog?.Unit(animationArchetype);
        public BattleEffectArt Effects => useCustomEffects ? effects : fallbackCatalog?.Effects(animationArchetype);
        public bool IsValid(bool dark, out string reason, bool importerPreflight = false)
        {
            reason = null;
            if (alienSpecId <= 0 || string.IsNullOrWhiteSpace(presentationKey)) reason = "유닛 ID와 표현 키가 필요합니다.";
            else if (useInBattle && (!useCustomBody || string.IsNullOrWhiteSpace(registeredGrade)))
                reason = "실전 외형은 정식 등급과 원본 포즈가 필요합니다.";
            else if (!System.Enum.IsDefined(typeof(BattleUnitVisual), animationArchetype)) reason = "지원하지 않는 연출 유형입니다.";
            else if (fallbackCatalog == null || fallbackCatalog.ReliefShader == null) reason = "표현 Catalog/Shader가 없습니다.";
            else if (Body?.Available(dark) != true || Effects?.Available != true) reason = "포즈·방향·효과 또는 DarkBold 이미지가 누락되었습니다.";
            else if (!importerPreflight && (Body.HasValidBounds != true || Effects.HasValidBounds != true)) reason = "포즈·효과의 모든 칸은 이미지 범위 안의 유효한 그림 영역이어야 합니다.";
            else if (!Positive(worldHeight) || !Positive(windupSeconds) || !Positive(attackSeconds) || !Positive(recoverSeconds)
                || !Finite(footOffset) || !Finite(frontMuzzle) || !Finite(sideMuzzle) || !Finite(rearMuzzle)) reason = "크기·위치·시간은 유한한 유효 값이어야 합니다.";
            else if (animationArchetype >= BattleUnitVisual.Puppeteer1 &&
                (fallbackCatalog.Doll?.Available(dark) != true || (!importerPreflight && !fallbackCatalog.Doll.HasValidBounds)))
                reason = "인형형 연출에는 이미지 범위 안의 유효한 Doll 포즈가 필요합니다.";
            return reason == null;
        }
        public Vector3 Muzzle(Vector3 foot, Vector3 target)
        {
            Vector3 delta = target - foot;
            bool side = Mathf.Abs(delta.x) > Mathf.Abs(delta.z) * .65f;
            Vector3 local = side ? sideMuzzle : delta.z > 0f ? rearMuzzle : frontMuzzle;
            if (side && delta.x < 0f) local.x = -local.x;
            return foot + BattleSpriteGeometry.ViewRotation * local;
        }
        public void ApplyArchetypeDefaults()
        {
            worldHeight = animationArchetype == BattleUnitVisual.Mecharon ? 1.36f : 1.44f;
            Vector3 front = animationArchetype == BattleUnitVisual.Mecharon ? new Vector3(.23f, .55f, -.065f)
                : animationArchetype == BattleUnitVisual.Diad ? new Vector3(.05f, .54f, -.065f) : new Vector3(.23f, .56f, -.045f);
            frontMuzzle = front * 1.6f;
            sideMuzzle = (animationArchetype == BattleUnitVisual.Mecharon ? new Vector3(.30f, .55f, -.065f) : front) * 1.6f;
            rearMuzzle = new Vector3(front.x, front.y, .065f) * 1.6f;
        }
        private static bool Positive(float v) => v > 0f && !float.IsInfinity(v) && !float.IsNaN(v);
        private static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }
}
