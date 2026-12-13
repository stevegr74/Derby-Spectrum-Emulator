namespace Derby.Tape;

public sealed partial class MountedTape
{
    // Fractional machine tick at the start of the current pulse; half a tick rounds to nearest.
    private int pulseClockPhase;

    private bool UsesCumulativeClock(TapeBlock block)
        => playbackClockHz > TapeTimingClockHz &&
            (block.IsLoadableRomBlock ? loadableTimingDivisor : nonRomTimingDivisor) == 1;

    private ulong GetPulseRunDuration(ulong sourceTicks, int phase)
        => sourceTicks / TapeTimingClockHz * (ulong)playbackClockHz
            + (sourceTicks % TapeTimingClockHz * (ulong)playbackClockHz + (uint)phase) / TapeTimingClockHz;

    private int AdvancePhase(int phase, ulong sourceTicks)
        => (int)(((sourceTicks % TapeTimingClockHz) * (ulong)playbackClockHz + (uint)phase) % TapeTimingClockHz);

    private void AdvancePulseClock(ulong sourceTicks)
        => pulseClockPhase = AdvancePhase(pulseClockPhase, sourceTicks);

    private ulong GetCurrentSourcePulse(TapeBlock block) => earPlaybackState switch
    {
        EarPlaybackState.Pilot => PositiveSourcePulse(block.PilotPulseLength),
        EarPlaybackState.SyncFirst => PositiveSourcePulse(block.SyncFirstPulseLength),
        EarPlaybackState.SyncSecond => PositiveSourcePulse(block.SyncSecondPulseLength),
        EarPlaybackState.Data => PositiveSourcePulse(GetCurrentSourceBitPulse(block)),
        EarPlaybackState.PureTone => PositiveSourcePulse(block.PureTonePulseLength),
        EarPlaybackState.PulseSequence => PositiveSourcePulse(block.PulseSequence![earPulseSequenceIndex]),
        EarPlaybackState.DirectRecording => PositiveSourcePulse(block.DirectRecordingSampleTStates),
        _ => 0
    };

    private static uint PositiveSourcePulse(int duration) => (uint)Math.Max(1, duration);

    private int GetBoundaryPulseClockPhase(int blockIndex)
    {
        const int nearest = TapeTimingClockHz / 2;
        if (playbackClockHz <= TapeTimingClockHz)
            return nearest;

        int start = Math.Min(GetEarPlaybackStartBlockIndex(initialBlockIndex), blockIndex);
        // A physical pause or stop starts a new signal run. Metadata and level changes do not.
        for (int i = blockIndex - 1; i >= start; i--)
        {
            TapeBlock block = blocks[i];
            if (block.PauseAfterBlockMs > 0 || block.Kind == TapeBlockKind.StopTape)
            {
                start = i + 1;
                break;
            }
        }

        int phase = nearest;
        for (int i = start; i < blockIndex; i++)
        {
            if (UsesCumulativeClock(blocks[i]))
                phase = AdvancePhase(phase, GetSourceBlockDuration(blocks[i]));
        }
        return phase;
    }

    private static ulong GetSourceBlockDuration(TapeBlock block)
    {
        switch (block.Kind)
        {
            case TapeBlockKind.Data:
                ulong length = (ulong)PositiveSourcePulse(block.PilotPulseLength) * block.PilotPulseCount;
                if (block.SyncFirstPulseLength != 0)
                    length += (ulong)block.SyncFirstPulseLength + PositiveSourcePulse(block.SyncSecondPulseLength);
                for (int i = 0; i < block.StreamByteCount; i++)
                    length += ScrubByteDuration(block, i, 2UL * PositiveSourcePulse(block.ZeroBitPulseLength),
                        2UL * PositiveSourcePulse(block.OneBitPulseLength));
                return length;
            case TapeBlockKind.PureTone:
                return (ulong)PositiveSourcePulse(block.PureTonePulseLength) * block.PureTonePulseCount;
            case TapeBlockKind.PulseSequence:
                ulong sum = 0;
                foreach (int pulse in block.PulseSequence!)
                    sum += PositiveSourcePulse(pulse);
                return sum;
            case TapeBlockKind.DirectRecording:
                return ((ulong)(block.DirectRecordingSamples!.Length - 1) * 8 + block.UsedBitsInLastByte)
                    * PositiveSourcePulse(block.DirectRecordingSampleTStates);
            default:
                return 0;
        }
    }
}
