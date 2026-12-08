namespace MyDefense.Battle.Presentation
{
    /// <summary>Presentation of the consumable on its authoritative board slot.</summary>
    public sealed class BattleInjectorCartridgeView : BattleBoardDnaSprite
    {
        public const string ResourcePath = "Battle/Presentation/Mutation/InjectorCartridge";
        protected override string ArtworkPath => ResourcePath;
        protected override float TintStrength => .2f;
        protected override float LocalSize => 1.95f;
    }
}
