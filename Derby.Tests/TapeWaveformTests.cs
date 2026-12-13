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

    [Fact]
    public void Pause_PreservesHighForOneMillisecondAndResumesAtEncodedDuration()
    {
        var tape = Tzx([0x12, 0xe5, 0x03, 3, 0, 0x20, 5, 0, 0x12, 0xab, 0x02, 4, 0]);
        Assert.False(tape.ReadEarBit(0));
        ulong tick = 0;
        bool level = false;
        foreach (int duration in new[] { 997, 997, 997, 3500, 14_000 + 683, 683 })
            AssertNextEdge(tape, ref tick, ref level, duration);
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
