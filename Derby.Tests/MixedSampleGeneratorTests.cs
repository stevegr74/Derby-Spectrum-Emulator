using System;
using Derby.Audio;
using Xunit;

namespace Derby.Tests
{
    public sealed class MixedSampleGeneratorTests
    {
        [Theory]
        [InlineData(SpectrumMachine.FrameTStates48, SpectrumMachine.CpuClockHz48, false)]
        [InlineData(SpectrumMachine.FrameTStates128, SpectrumMachine.CpuClockHz128, true)]
        public void GenerateFrameSamples_KeepsBeeperLowBetweenFrames(int frameTStates, int cpuClockHz, bool hasAy)
        {
            // One sample per CPU T-state isolates frame continuity from sample rounding.
            var mixer = new MixedSampleGenerator((uint)cpuClockHz);
            var ayGenerator = new AySampleGenerator((uint)cpuClockHz);
            var registers = new byte[16];
            registers[0] = 64;
            registers[7] = 0x3E;
            registers[8] = 15;
            var ay = hasAy ? new AyAudioState(registers) : null;
            int rise = frameTStates / 4;
            int fall = frameTStates / 2;
            var idle = new AudioFrame(frameTStates, cpuClockHz, false, false, Array.Empty<BeeperEvent>(), ay);
            var pulse = new AudioFrame(frameTStates, cpuClockHz, false, false,
                new[] { new BeeperEvent(rise, true), new BeeperEvent(fall, false) }, ay);

            foreach (var frame in new[] { idle, pulse, idle })
            {
                short[] expected = ayGenerator.GenerateFrameSamples(frame);
                for (int i = 0; i < expected.Length; i++)
                    expected[i] += (short)(frame == pulse && i >= rise && i < fall ? 6000 : -6000);

                Assert.Equal(expected, mixer.GenerateFrameSamples(frame));
            }
        }
    }
}
