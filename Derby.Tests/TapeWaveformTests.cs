using Derby.Tape;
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
    [InlineData(0x00, 17_714_411, 17_714_824)]
    [InlineData(0xff, 7_080_931, 7_081_096)]
    public void Original128K_CharacterizesOpenPerPulseRoundingDrift(byte flag, int actual, int cumulative)
    {
        const int clock = 3_546_900;
        const int sourceClock = 3_500_000;
        int pilotPulses = flag < 0x80 ? 8063 : 3223;
        var tape = StandardTzx(flag);
        tape.ConfigurePlaybackClock(clock);
        tape.Reset();
        Assert.False(tape.ReadEarBit(0));

        // Characterization, not a target: scaling the total would keep tape time aligned.
        Assert.Equal(cumulative, (pilotPulses * 2168L * clock + sourceClock / 2) / sourceClock);
        Assert.False(tape.ReadEarBit((ulong)actual - 1));
        Assert.True(tape.ReadEarBit((ulong)actual));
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
    [InlineData(3_500_000, 683, 937)]
    [InlineData(3_546_900, 692, 950)]
    public void PureData_RecordsExactPulseWidthsAtEachPlaybackClock(int clock, int zero, int one)
    {
        var tape = Tzx([0x14, 0xab, 0x02, 0xa9, 0x03, 5, 0, 0, 1, 0, 0, 0xaf]);
        tape.ConfigurePlaybackClock(clock);
        tape.Reset();
        Assert.False(tape.ReadEarBit(0));
        ulong tick = 0;
        bool level = false;
        foreach (int duration in new[] { one, one, zero, zero, one, one, zero, zero, one, one })
            AssertNextEdge(tape, ref tick, ref level, duration);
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

    private static void AssertNextEdge(MountedTape tape, ref ulong tick, ref bool level, int duration)
    {
        tick += (ulong)duration;
        Assert.Equal(level, tape.ReadEarBit(tick - 1));
        level = !level;
        Assert.Equal(level, tape.ReadEarBit(tick));
    }
}
