using Fusion;

// Only the graphical QA clone references this component. Keep Fusion's allocation and destruction path.
public sealed class WindowMonsterProvider : NetworkObjectProviderDefault
{
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
    public override void ReleaseInstance(NetworkRunner runner, in NetworkObjectReleaseContext context)
    {
        var timing = BattleWindowTiming.Active;
        if (timing == null || !context.Object ||
            !context.Object.TryGetComponent<MyDefense.Battle.BattleMonsterNetworkState>(out _))
        {
            base.ReleaseInstance(runner, context);
            return;
        }
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        base.ReleaseInstance(runner, context);
        timing.Returned(start, System.Diagnostics.Stopwatch.GetTimestamp());
    }
#endif
}
