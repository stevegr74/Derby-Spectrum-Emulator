using Derby.Tape;
using System.Text.Json;
using Xunit;

namespace Derby.Tests;

public class TapeWaveformTests
{
    [Theory]
    [InlineData(0x00, 8063)]
    [InlineData(0xff, 3223)]
    public void StandardTapAndTzx_KeepOddPilotCountAndSyncOrder(byte flag, int pilotPulses)
    {
        byte[] tap = [3, 0, flag, 0xa5, (byte)(flag ^ 0xa5)];
        foreach (MountedTape tape in new[]
        {
            new MountedTape("standard TAP", TapLoader.ParseBlocks(tap),
                initialEarLevelHigh: false, allowRomLoadTraps: false),
            StandardTzx(flag)
        })
        {
            Assert.False(tape.ReadEarBit(0));
            ulong tick = 0;
            bool level = false;
            for (int i = 0; i < pilotPulses; i++)
                AssertNextEdge(tape, ref tick, ref level, 2168);

            AssertNextEdge(tape, ref tick, ref level, 667);
            AssertNextEdge(tape, ref tick, ref level, 735);
            int firstBitPulse = (flag & 0x80) == 0 ? 855 : 1710;
            AssertNextEdge(tape, ref tick, ref level, firstBitPulse);
            AssertNextEdge(tape, ref tick, ref level, firstBitPulse);
        }
    }

    [Theory]
    [InlineData(0x00, 17_714_824)]
    [InlineData(0xff, 7_081_096)]
    public void Original128K_KeepsTheCompletePilotAlignedToSourceTime(byte flag, int cumulative)
    {
        const int clock = 3_546_900;
        const int sourceClock = 3_500_000;
        int pilotPulses = flag < 0x80 ? 8063 : 3223;
        var tape = StandardTzx(flag);
        tape.ConfigurePlaybackClock(clock);
        tape.Reset();
        Assert.False(tape.ReadEarBit(0));

        Assert.Equal(cumulative, (pilotPulses * 2168L * clock + sourceClock / 2) / sourceClock);
        Assert.False(tape.ReadEarBit((ulong)cumulative - 1));
        Assert.True(tape.ReadEarBit((ulong)cumulative));
    }

    [Fact]
    public void TurboData_UsesEncodedPilotCountAndOnlyFivePayloadBits()
    {
        var tape = Tzx(
            [0x11, 0xe5, 0x03, 0x37, 0x01, 0xbf, 0x01, 0xab, 0x02, 0xa9, 0x03,
                5, 0, 5, 0, 0, 1, 0, 0, 0xaf,
             0x13, 1, 0x37, 0x01]);
        Assert.False(tape.ReadEarBit(0));
        ulong tick = 0;
        bool level = false;
        foreach (int duration in new[] { 997, 997, 997, 997, 997, 311, 447,
            937, 937, 683, 683, 937, 937, 683, 683, 937, 937, 311 })
            AssertNextEdge(tape, ref tick, ref level, duration);
    }

    [Theory]
    [InlineData(3_500_000)]
    [InlineData(3_546_900)]
    public void ConsecutiveTurboRecords_KeepSyncAndDataAlignedAcrossBoundariesAndPauses(int clock)
    {
        var tape = Tzx([
            0x11, 0xe5, 0x03, 0x37, 0x01, 0xbf, 0x01, 0xab, 0x02, 0xa9, 0x03,
                6, 0, 5, 0, 0, 1, 0, 0, 0xaf,
            0x11, 0x2b, 0x03, 0x01, 0x01, 0x91, 0x01, 0xfd, 0x01, 0x01, 0x03,
                8, 0, 8, 5, 0, 1, 0, 0, 0x53,
            0x11, 0xcf, 0x02, 0x1b, 0x01, 0xc9, 0x01, 0x2d, 0x02, 0x5f, 0x03,
                10, 0, 3, 7, 0, 1, 0, 0, 0x6f,
            0x11, 0x43, 0x04, 0x75, 0x01, 0x1d, 0x02, 0x69, 0x02, 0xcb, 0x03,
                12, 0, 4, 0, 0, 1, 0, 0, 0x96]);
        tape.ConfigurePlaybackClock(clock);
        tape.Reset();
        Assert.False(tape.ReadEarBit(0));

        ulong tick = 0;
        bool level = false;
        AssertPulseRun(tape, ref tick, ref level, clock, [
            997, 997, 997, 997, 997, 997, 311, 447,
            937, 937, 683, 683, 937, 937, 683, 683, 937, 937,
            811, 811, 811, 811, 811, 811, 811, 811, 257, 401,
            509, 509, 769, 769, 509, 509, 769, 769, 509, 509, 509, 509, 769, 769, 769, 769]);
        AssertLowPause(tape, ref tick, clock, 5);
        AssertPulseRun(tape, ref tick, ref level, clock, [
            719, 719, 719, 719, 719, 719, 719, 719, 719, 719, 283, 457,
            557, 557, 863, 863, 863, 863]);
        AssertLowPause(tape, ref tick, clock, 7);
        ulong tapeEnd = tick + ToMachineTick(12 * 1091 + 373 + 541 + 4 * 971 + 4 * 617, clock);
        AssertPulseRun(tape, ref tick, ref level, clock, [
            1091, 1091, 1091, 1091, 1091, 1091, 1091, 1091, 1091, 1091, 1091, 1091, 373, 541,
            971, 971, 617, 617, 617, 617, 971]);
        Assert.True(tape.ReadEarBit(tapeEnd - 1));
        Assert.False(tape.HasCompletedPlayback);
        Assert.False(tape.ReadEarBit(tapeEnd));
        Assert.True(tape.HasCompletedPlayback);
    }

    [Theory]
    [InlineData(3_500_000)]
    [InlineData(3_546_900)]
    public void PureData_RoundsEachCumulativeEdgeAtThePlaybackClock(int clock)
    {
        var tape = Tzx([0x14, 0xab, 0x02, 0xa9, 0x03, 5, 0, 0, 1, 0, 0, 0xaf]);
        tape.ConfigurePlaybackClock(clock);
        tape.Reset();
        Assert.False(tape.ReadEarBit(0));
        ulong tick = 0;
        bool level = false;
        ulong sourceTick = 0;
        foreach (int duration in new[] { 937, 937, 683, 683, 937, 937, 683, 683, 937, 937 })
        {
            sourceTick += (ulong)duration;
            AssertNextEdge(tape, ref tick, ref level, (int)(ToMachineTick(sourceTick, clock) - tick));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Original128K_ScrubAndQuickStateResumeMatchUninterruptedEdges(bool direct)
    {
        byte[] signal = direct
            ? [0x15, 251, 0, 0, 0, 8, 3, 0, 0, 0x55, 0x55, 0x55]
            : [0x14, 0xab, 0x02, 0xa9, 0x03, 8, 0, 0, 3, 0, 0, 0x55, 0x55, 0x55];
        byte[] blocks = [0x12, 0xe5, 0x03, 1, 0, 0x2b, 1, 0, 0, 0, 0, .. signal];
        const int clock = 3_546_900;
        const ulong anchor = 50_000;
        ulong start = ToMachineTick(997, clock);
        ulong signalSourceTicks = direct ? 24 * 251UL : 24 * (683UL + 937);
        ulong end = ToMachineTick(997 + signalSourceTicks, clock);
        ulong offset = (end - start) / 2;

        var live = Tzx(blocks);
        var seek = Tzx(blocks);
        var restored = Tzx(blocks);
        foreach (var tape in new[] { live, seek, restored })
        {
            tape.ConfigurePlaybackClock(clock);
            tape.Reset();
        }

        live.ReadEarBit(0);
        Assert.True(seek.Scrub(2.5));
        _ = seek.RenderPreview();
        string json = JsonSerializer.Serialize(seek.CaptureQuickState());
        restored.RestoreQuickState(JsonSerializer.Deserialize<MountedTape.QuickState>(json)!);
        seek.ResumePlayback(anchor);
        restored.ResumePlayback(anchor);
        for (ulong elapsed = 0; elapsed < end - start - offset; elapsed++)
        {
            bool expected = live.ReadEarBit(start + offset + elapsed);
            Assert.Equal(expected, seek.ReadEarBit(anchor + elapsed));
            Assert.Equal(expected, restored.ReadEarBit(anchor + elapsed));
        }
    }

    [Fact]
    public void LegacyQuickStateWithoutRoundingPhasePreservesTheInFlightEdge()
    {
        var tape = StandardTzx(0xff);
        tape.ConfigurePlaybackClock(3_546_900);
        tape.Reset();
        Assert.False(tape.ReadEarBit(0));
        Assert.False(tape.ReadEarBit(1000));
        MountedTape.QuickState state = tape.CaptureQuickState();
        state.PulseClockPhase = null;
        var restored = StandardTzx(0xff);
        restored.ConfigurePlaybackClock(3_546_900);
        restored.RestoreQuickState(JsonSerializer.Deserialize<MountedTape.QuickState>(JsonSerializer.Serialize(state))!);
        Assert.False(restored.ReadEarBit(2196));
        Assert.True(restored.ReadEarBit(2197));
    }

    [Fact]
    public void Original128K_BlockSeekAndLiveQuickStatePreserveFractionAcrossBlocks()
    {
        byte[] blocks = [0x12, 0xe5, 0x03, 1, 0, 0x2b, 1, 0, 0, 0, 0, 0x12, 0xab, 0x02, 4, 0];
        var live = Tzx(blocks);
        var seek = Tzx(blocks);
        var restored = Tzx(blocks);
        foreach (var tape in new[] { live, seek, restored })
        {
            tape.ConfigurePlaybackClock(3_546_900);
            tape.Reset();
        }
        Assert.False(live.ReadEarBit(0));
        Assert.False(live.ReadEarBit(1400));
        string json = JsonSerializer.Serialize(live.CaptureQuickState());
        restored.RestoreQuickState(JsonSerializer.Deserialize<MountedTape.QuickState>(json)!);
        Assert.True(seek.SeekToBlock(2));
        Assert.True(seek.ResumePlayback(1010));
        Assert.False(seek.ReadEarBit(1010));
        Assert.False(seek.ReadEarBit(1400));
        for (ulong t = 1401; t < 3000; t++)
        {
            bool expected = live.ReadEarBit(t);
            Assert.Equal(expected, seek.ReadEarBit(t));
            Assert.Equal(expected, restored.ReadEarBit(t));
        }
    }

    [Fact]
    public void ToneToPulseSequence_CarriesLevelAcrossOddBoundary()
    {
        var tape = Tzx([0x12, 0xe5, 0x03, 3, 0, 0x13, 3, 0x37, 0x01, 0xbf, 0x01, 0xab, 0x02]);
        Assert.False(tape.ReadEarBit(0));
        ulong tick = 0;
        bool level = false;
        foreach (int duration in new[] { 997, 997, 997, 311, 447, 683 })
            AssertNextEdge(tape, ref tick, ref level, duration);
    }

    [Theory]
    [InlineData(3_500_000)]
    [InlineData(3_546_900)]
    public void Pause_PreservesHighForOneMillisecondAndResumesAtEncodedDuration(int clock)
    {
        var tape = Tzx([0x12, 0xe5, 0x03, 3, 0, 0x20, 5, 0, 0x12, 0xab, 0x02, 4, 0]);
        tape.ConfigurePlaybackClock(clock);
        tape.Reset();
        Assert.False(tape.ReadEarBit(0));
        ulong tick = 0;
        bool level = false;
        AssertPulseRun(tape, ref tick, ref level, clock, [997, 997, 997]);
        ulong pauseEnd = tick + ToMachineTick(17_500, clock);
        AssertNextEdge(tape, ref tick, ref level, (int)ToMachineTick(3500, clock));
        Assert.False(tape.ReadEarBit(pauseEnd - 1));
        Assert.False(tape.ReadEarBit(pauseEnd));
        tick = pauseEnd;
        AssertPulseRun(tape, ref tick, ref level, clock, [683, 683]);
    }

    [Theory]
    [InlineData(3_500_000)]
    [InlineData(3_546_900)]
    public void MultiBlockTzx_KeepsContinuousBoundariesAndRestartsClockAfterTimedPauses(int clock)
    {
        var tape = MultiBlockTzx(clock);
        ulong tick = 0;
        bool level = tape.ReadEarBit(0);
        Assert.False(level);
        AssertPulseRun(tape, ref tick, ref level, clock, FirstWaveformRun);
        AssertLowPause(tape, ref tick, clock, 5);
        AssertPulseRun(tape, ref tick, ref level, clock, SecondWaveformRun);
        AssertLowPause(tape, ref tick, clock, 7);
        // The final pulse meets end-of-tape rather than another active block.
        AssertPulseRun(tape, ref tick, ref level, clock, LastWaveformRun[..^1]);
    }

    [Theory]
    [InlineData(3_500_000, true)]
    [InlineData(3_546_900, true)]
    [InlineData(3_500_000, false)]
    [InlineData(3_546_900, false)]
    public void MultiBlockTzx_ManualPauseKeepsRemainingTimeToFirstEdge(int clock, bool insideTimedPause)
    {
        var tape = MultiBlockTzx(clock);
        Assert.False(tape.ReadEarBit(0));
        ulong runEnd = ToMachineTick(6366, clock);
        ulong nextRun = runEnd + ToMachineTick(17_500, clock);
        ulong firstEdge = nextRun + ToMachineTick(683, clock);
        ulong pauseAt = (insideTimedPause ? runEnd : nextRun) + 197;
        const ulong hostWait = 50_011;

        Assert.False(tape.ReadEarBit(pauseAt));
        Assert.True(tape.PausePlayback(pauseAt));
        Assert.False(tape.ReadEarBit(pauseAt + hostWait - 1));
        Assert.True(tape.ResumePlayback(pauseAt + hostWait));
        Assert.False(tape.ReadEarBit(firstEdge + hostWait - 1));
        Assert.True(tape.ReadEarBit(firstEdge + hostWait));
        Assert.False(tape.ReadEarBit(nextRun + ToMachineTick(2 * 683, clock) + hostWait));
    }

    [Theory]
    [InlineData(3_500_000)]
    [InlineData(3_546_900)]
    public void MultiBlockTzx_StopMarkerHoldsUntilResumeThenClocksTheFirstPulse(int clock)
    {
        var tape = MultiBlockTzx(clock, stopBeforeLastRun: true);
        Assert.False(tape.ReadEarBit(0));
        ulong stopAt = ToMachineTick(6366, clock) + ToMachineTick(17_500, clock)
            + ToMachineTick(11_086, clock) + ToMachineTick(24_500, clock);
        Assert.False(tape.ReadEarBit(stopAt - 1));
        Assert.False(tape.IsPausedByStopMarker);
        Assert.False(tape.ReadEarBit(stopAt));
        Assert.True(tape.IsPausedByStopMarker);

        const ulong resumeAt = 140_003;
        Assert.False(tape.ReadEarBit(resumeAt - 1));
        Assert.True(tape.ResumePlayback(resumeAt));
        ulong firstEdge = resumeAt + ToMachineTick(419, clock);
        Assert.False(tape.ReadEarBit(firstEdge - 1));
        Assert.True(tape.ReadEarBit(firstEdge));
        Assert.False(tape.ReadEarBit(resumeAt + ToMachineTick(419 + 577, clock)));
    }

    private static readonly int[] FirstWaveformRun = [997, 997, 997, 997, 311, 447, 683, 937];
    private static readonly int[] SecondWaveformRun =
        [683, 683, 683, 683, 937, 937, 683, 683, 937, 937, 683, 683, 937, 937];
    private static readonly int[] LastWaveformRun = [419, 577, 751, 863, 911, 911, 911, 911];

    private static MountedTape MultiBlockTzx(int clock, bool stopBeforeLastRun = false)
    {
        byte[] stop = stopBeforeLastRun ? [0x20, 0, 0] : [];
        var tape = Tzx([
            0x12, 0xe5, 0x03, 4, 0,
            0x13, 4, 0x37, 0x01, 0xbf, 0x01, 0xab, 0x02, 0xa9, 0x03,
            0x20, 5, 0,
            0x12, 0xab, 0x02, 4, 0,
            0x14, 0xab, 0x02, 0xa9, 0x03, 5, 7, 0, 1, 0, 0, 0xaf,
            .. stop,
            0x13, 4, 0xa3, 0x01, 0x41, 0x02, 0xef, 0x02, 0x5f, 0x03,
            0x12, 0x8f, 0x03, 4, 0]);
        tape.ConfigurePlaybackClock(clock);
        tape.Reset();
        return tape;
    }

    private static void AssertPulseRun(MountedTape tape, ref ulong tick, ref bool level, int clock, int[] pulses)
    {
        ulong sourceTick = 0;
        ulong start = tick;
        foreach (int pulse in pulses)
        {
            sourceTick += (ulong)pulse;
            AssertNextEdge(tape, ref tick, ref level, (int)(start + ToMachineTick(sourceTick, clock) - tick));
        }
    }

    private static void AssertLowPause(MountedTape tape, ref ulong tick, int clock, uint milliseconds)
    {
        Assert.False(tape.ReadEarBit(tick));
        tick += ToMachineTick(milliseconds * 3500, clock);
        Assert.False(tape.ReadEarBit(tick - 1));
        Assert.False(tape.ReadEarBit(tick));
    }

    [Fact]
    public void DirectRecording_UsesAbsoluteLevelsAndIgnoresUnusedFinalBit()
    {
        var tape = Tzx([0x15, 251, 0, 0, 0, 7, 1, 0, 0, 0x32, 0x2b, 1, 0, 0, 0, 0,
            0x12, 0xab, 0x02, 2, 0]);
        Assert.False(tape.ReadEarBit(0));
        ulong tick = 0;
        bool level = false;
        foreach (int duration in new[] { 502, 502, 502, 251, 683 })
            AssertNextEdge(tape, ref tick, ref level, duration);
    }

    [Theory]
    [InlineData(3_500_000, false)]
    [InlineData(3_500_000, true)]
    [InlineData(3_546_900, false)]
    [InlineData(3_546_900, true)]
    public void MixedRecords_NoPause_KeepEdgesAcrossSeekAndQuickState(int clock, bool startHigh)
    {
        // 101, 01 and 0011100 (or 1100011). All unused low bits are set.
        byte[] blocks = [
            0x11, 0xe5, 0x03, 0x37, 0x01, 0xbf, 0x01, 0xab, 0x02, 0xa9, 0x03,
            6, 0, 3, 0, 0, 1, 0, 0, 0xbf,
            0x14, 0xfd, 0x01, 0x01, 0x03, 2, 0, 0, 1, 0, 0, 0x7f,
            0x15, 251, 0, 0, 0, 7, 1, 0, 0, (byte)(startHigh ? 0xc7 : 0x39),
            0x13, 3, 0xa3, 0x01, 0x41, 0x02, 0xef, 0x02];
        MountedTape Create()
        {
            var tape = Tzx(blocks);
            tape.ConfigurePlaybackClock(clock);
            tape.Reset();
            return tape;
        }

        int[] widths = [997, 997, 997, 997, 997, 997, 311, 447, 937, 937, 683, 683, 937, 937,
            509, 509, 769, 769, 502, 753, 502, 419, 577, 751];
        var live = Create();
        var edges = new List<ulong>();
        ulong source = 0;
        for (int i = 0; i < widths.Length; i++)
        {
            // A direct recording sets its first level rather than toggling the previous one.
            // The following pulse starts at the last recorded level (TZX 1.20).
            if (i != 0 && (i != 18 || !startHigh) && i != 21)
                edges.Add(ToMachineTick(source, clock));
            source += (ulong)widths[i];
        }
        ulong end = ToMachineTick(source, clock);
        bool high = false;
        int next = 0;
        for (ulong tick = 0; tick < end; tick++)
        {
            if (next < edges.Count && tick == edges[next])
            {
                high = !high;
                next++;
            }
            if (high != live.ReadEarBit(tick))
                Assert.Fail($"Unexpected EAR at {tick}, expected {high}: {live.DebugPlaybackState}");
        }
        Assert.Equal(!startHigh, live.ReadEarBit(end));
        Assert.True(live.HasCompletedPlayback);

        ulong At(int count) => ToMachineTick((ulong)widths.Take(count).Sum(), clock);
        foreach ((int index, int first, int limit) in new[] { (1, 14, 18), (2, 18, 21), (3, 21, 24) })
        {
            ulong boundary = At(first);
            var seek = Create();
            Assert.True(seek.SeekToBlock(index));
            Assert.True(seek.ResumePlayback(boundary));
            ulong midpoint = boundary + (At(limit) - boundary) / 2;
            var scrub = Create();
            Assert.True(scrub.Scrub(index + 0.5));
            Assert.True(scrub.ResumePlayback(midpoint));
            var original = Create();
            original.ReadEarBit(0);
            original.ReadEarBit(boundary - 1);
            var restored = Create();
            string json = JsonSerializer.Serialize(original.CaptureQuickState());
            restored.RestoreQuickState(JsonSerializer.Deserialize<MountedTape.QuickState>(json)!);
            for (ulong tick = boundary; tick <= end; tick++)
            {
                bool expected = original.ReadEarBit(tick);
                Assert.Equal(expected, restored.ReadEarBit(tick));
                Assert.Equal(expected, seek.ReadEarBit(tick));
                if (tick >= midpoint)
                    Assert.Equal(expected, scrub.ReadEarBit(tick));
            }
            Assert.True(restored.HasCompletedPlayback);
            Assert.True(seek.HasCompletedPlayback);
            Assert.True(scrub.HasCompletedPlayback);
        }
    }

    [Fact]
    public void Seek_AccumulatesOddPulsesButStopsAtSilenceAndAbsoluteLevels()
    {
        var tape = Tzx([
            0x12, 0xe5, 0x03, 3, 0,
            0x13, 1, 0x37, 0x01,
            0x12, 0xe5, 0x03, 1, 0,
            0x20, 5, 0,
            0x12, 0xe5, 0x03, 2, 0,
            0x2b, 1, 0, 0, 0, 1,
            0x12, 0xe5, 0x03, 1, 0,
            0x13, 1, 0x37, 0x01]);
        foreach ((int index, bool expected) in new[] { (1, true), (2, false), (4, false), (6, true), (7, false) })
        {
            Assert.True(tape.SeekToBlock(index));
            Assert.True(tape.ResumePlayback(0));
            Assert.Equal(expected, tape.ReadEarBit(0));
        }
    }

    private static MountedTape StandardTzx(byte flag)
        => Tzx([0x10, 0xe8, 0x03, 3, 0, flag, 0xa5, (byte)(flag ^ 0xa5)]);

    private static MountedTape Tzx(byte[] blocks)
    {
        byte[] image = [.. "ZXTape!"u8, 0x1a, 1, 20, .. blocks];
        return new MountedTape("waveform TZX", TzxLoader.ParseBlocks(image),
            initialEarLevelHigh: false, allowRomLoadTraps: false);
    }

    private static ulong ToMachineTick(ulong sourceTick, int clock)
        => (sourceTick * (ulong)clock + 1_750_000) / 3_500_000;

    private static void AssertNextEdge(MountedTape tape, ref ulong tick, ref bool level, int duration)
    {
        tick += (ulong)duration;
        Assert.Equal(level, tape.ReadEarBit(tick - 1));
        level = !level;
        Assert.Equal(level, tape.ReadEarBit(tick));
    }
}
