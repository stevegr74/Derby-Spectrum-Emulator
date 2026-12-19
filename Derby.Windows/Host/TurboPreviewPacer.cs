namespace Derby;

internal sealed class TurboPreviewPacer(long interval)
{
    private long? nextTick;

    public bool TryAdvance(long now)
    {
        if (nextTick is long deadline && now < deadline)
            return false;

        // Keep the original cadence even if frames arrive late or a slot is missed.
        long elapsedInSlot = nextTick is long previous ? (now - previous) % interval : 0;
        nextTick = now + interval - elapsedInSlot;
        return true;
    }

    public void Reset() => nextTick = null;
}
