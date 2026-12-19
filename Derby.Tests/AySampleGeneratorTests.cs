
using System;
using System.Collections.Generic;
using System.Linq;
using Derby.Audio;
using Xunit;

namespace Derby.Tests
{
    public class AySampleGeneratorTests
    {
        [Fact]
        public void GenerateFrameSamples_ProducesAudibleTone_WhenChannelAEnabled()
        {
            var generator = new AySampleGenerator(44100);
            var ayState = new AyAudioState(new byte[16]
            {
                0x20, 0x00,
                0x00, 0x00,
                0x00, 0x00,
                0x00,
                0b00111110,
                0x0F, 0x00, 0x00,
                0x00, 0x00, 0x00, 0x00, 0x00
            });
            var frame = new AudioFrame(SpectrumMachine.FrameTStates128, SpectrumMachine.CpuClockHz128, false, false, Array.Empty<BeeperEvent>(), ayState);

            short[] samples = generator.GenerateFrameSamples(frame);

            Assert.Contains(samples, s => s > 0);
            Assert.Contains(samples, s => s == 0);
        }

        [Fact]
        public void GenerateFrameSamples_ReturnsSilence_WhenToneDisabledInMixer()
        {
            var generator = new AySampleGenerator(44100);
            var ayState = new AyAudioState(new byte[16]
            {
                0x20, 0x00,
                0x00, 0x00,
                0x00, 0x00,
                0x00,
                0b00111111,
                0x0F, 0x00, 0x00,
                0x00, 0x00, 0x00, 0x00, 0x00
            });
            var frame = new AudioFrame(SpectrumMachine.FrameTStates128, SpectrumMachine.CpuClockHz128, false, false, Array.Empty<BeeperEvent>(), ayState);

            short[] samples = generator.GenerateFrameSamples(frame);

            Assert.True(samples.All(s => s == 0));
        }

        [Fact]
        public void GenerateFrameSamples_UsesEnvelopeLevels_WhenEnvelopeVolumeEnabled()
        {
            var generator = new AySampleGenerator(44100);
            var ayState = new AyAudioState(new byte[16]
            {
                0x10, 0x00,
                0x00, 0x00,
                0x00, 0x00,
                0x00,
                0b00111110,
                0x10, 0x00, 0x00,
                0x01, 0x00, 0x0C, 0x00, 0x00
            });
            var frame = new AudioFrame(SpectrumMachine.FrameTStates128, SpectrumMachine.CpuClockHz128, false, false, Array.Empty<BeeperEvent>(), ayState);

            short[] samples = generator.GenerateFrameSamples(frame);
            int distinctLevels = samples.Where(sample => sample > 0).Distinct().Count();

            Assert.True(distinctLevels > 4);
        }

        [Fact]
        public void GenerateFrameSamples_HoldsLow_ForOneShotDecayEnvelope()
        {
            var generator = new AySampleGenerator(44100);
            var ayState = new AyAudioState(new byte[16]
            {
                0x10, 0x00,
                0x00, 0x00,
                0x00, 0x00,
                0x00,
                0b00111110,
                0x10, 0x00, 0x00,
                0x01, 0x00, 0x00, 0x00, 0x00
            });
            var frame = new AudioFrame(SpectrumMachine.FrameTStates128, SpectrumMachine.CpuClockHz128, false, false, Array.Empty<BeeperEvent>(), ayState);

            short[] samples = generator.GenerateFrameSamples(frame);
            short[] tail = samples.Skip(Math.Max(0, samples.Length - 64)).ToArray();

            Assert.All(tail, sample => Assert.Equal((short)0, sample));
        }

        [Fact]
        public void GenerateFrameSamples_ReturnsToSilence_ForOneShotAttackEnvelope()
        {
            var generator = new AySampleGenerator(44100);
            var ayState = new AyAudioState(new byte[16]
            {
                0x10, 0x00,
                0x00, 0x00,
                0x00, 0x00,
                0x00,
                0b00111110,
                0x10, 0x00, 0x00,
                0x01, 0x00, 0x04, 0x00, 0x00
            });
            var frame = new AudioFrame(SpectrumMachine.FrameTStates128, SpectrumMachine.CpuClockHz128, false, false, Array.Empty<BeeperEvent>(), ayState);

            short[] samples = generator.GenerateFrameSamples(frame);
            short[] tail = samples.Skip(Math.Max(0, samples.Length - 64)).ToArray();

            Assert.Contains(samples, sample => sample > 0);
            Assert.All(tail, sample => Assert.Equal((short)0, sample));
        }

        [Fact]
        public void GenerateFrameSamples_ProducesAudibleNoise_WhenNoiseEnabledAndToneDisabled()
        {
            var generator = new AySampleGenerator(44100);
            var ayState = new AyAudioState(new byte[16]
            {
                0x00, 0x00,
                0x00, 0x00,
                0x00, 0x00,
                0x01,
                0b00110111,
                0x0F, 0x00, 0x00,
                0x00, 0x00, 0x00, 0x00, 0x00
            });
            var frame = new AudioFrame(SpectrumMachine.FrameTStates128, SpectrumMachine.CpuClockHz128, false, false, Array.Empty<BeeperEvent>(), ayState);

            short[] samples = generator.GenerateFrameSamples(frame);

            Assert.Contains(samples, s => s > 0);
            Assert.Contains(samples, s => s == 0);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        [InlineData(7)]
        [InlineData(31)]
        public void GenerateFrameSamples_NoiseShiftsEverySixteenAyClocksPerPeriod(int period)
        {
            const int cpuClock = 3_584_000;
            const int tStatesPerSample = 16; // Eight AY input clocks.
            var generator = new AySampleGenerator(cpuClock / tStatesPerSample);
            var registers = new byte[16];
            registers[6] = (byte)period;
            registers[7] = 0x37; // Channel A, noise only.
            registers[8] = 0x0F;
            var frame = new AudioFrame(tStatesPerSample * period * 512, cpuClock, false, false,
                Array.Empty<BeeperEvent>(), new AyAudioState(registers));
            short[] samples = generator.GenerateFrameSamples(frame);
            var edges = Enumerable.Range(1, samples.Length - 1)
                .Where(index => samples[index] != samples[index - 1]).ToArray();

            // Several consecutive LFSR bits can have the same value, hiding shifts.
            Assert.True(edges.Length > 2);
            var edgeDistances = edges.Zip(edges.Skip(1), (first, second) => second - first).ToArray();
            Assert.Equal(2 * period, edgeDistances.Min());
            Assert.All(edgeDistances, distance => Assert.Equal(0, distance % (2 * period)));
        }

        [Theory]
        [InlineData(0x09, true, false)]
        [InlineData(0x0B, true, true)]
        [InlineData(0x0D, false, true)]
        [InlineData(0x0F, false, false)]
        [InlineData(0x04, false, false)]
        public void GenerateFrameSamples_EnvelopeHoldHonoursAlternate(int shape, bool startsHigh, bool holdsHigh)
        {
            const int cpuClock = 3_584_000;
            const int tStatesPerSample = 32; // Sixteen AY input clocks.
            var generator = new AySampleGenerator(cpuClock / tStatesPerSample);
            var registers = new byte[16];
            registers[0] = 0xFF; // Keep the channel A tone high for the whole probe.
            registers[1] = 0x0F;
            registers[7] = 0x3E;
            registers[8] = 0x10;
            registers[11] = 3;
            var initial = new AyAudioState(registers);
            registers[13] = (byte)shape;
            var frame = new AudioFrame(tStatesPerSample * 96, cpuClock, false, false,
                Array.Empty<BeeperEvent>(), new AyAudioState(registers), initial,
                new[] { new AyRegisterWrite(0, 13, (byte)shape) });
            short[] samples = generator.GenerateFrameSamples(frame);
            const short high = 7680;
            const short low = 0;

            Assert.Equal(startsHigh ? high : low, samples[0]);
            Assert.Equal(startsHigh ? low : high, samples[46]);
            Assert.All(samples.Skip(47), sample => Assert.Equal(holdsHigh ? high : low, sample));
        }

        [Fact]
        public void GenerateFrameSamples_AppliesMidFrameToneWrite()
        {
            var generator = new AySampleGenerator(44100);
            var initialState = new AyAudioState(new byte[16]
            {
                0x40, 0x00,
                0x00, 0x00,
                0x00, 0x00,
                0x00,
                0b00111110,
                0x0F, 0x00, 0x00,
                0x00, 0x00, 0x00, 0x00, 0x00
            });
            var endState = new AyAudioState(new byte[16]
            {
                0x08, 0x00,
                0x00, 0x00,
                0x00, 0x00,
                0x00,
                0b00111110,
                0x0F, 0x00, 0x00,
                0x00, 0x00, 0x00, 0x00, 0x00
            });
            var writes = new List<AyRegisterWrite>
            {
                new AyRegisterWrite(SpectrumMachine.FrameTStates128 / 2, 0, 0x08)
            };
            var frame = new AudioFrame(
                SpectrumMachine.FrameTStates128,
                SpectrumMachine.CpuClockHz128,
                false,
                false,
                Array.Empty<BeeperEvent>(),
                endState,
                initialState,
                writes);

            short[] samples = generator.GenerateFrameSamples(frame);
            int halfway = samples.Length / 2;

            int firstHalfTransitions = CountTransitions(samples.Take(halfway));
            int secondHalfTransitions = CountTransitions(samples.Skip(halfway));

            Assert.True(secondHalfTransitions > firstHalfTransitions);
        }

        [Fact]
        public void AyAudioState_IsImmutable_FromSourceArray()
        {
            byte[] registers = new byte[16];
            registers[0] = 0x34;

            var state = new AyAudioState(registers);
            registers[0] = 0x12;

            Assert.Equal((byte)0x34, state.ReadRegister(0));
        }

        private static int CountTransitions(IEnumerable<short> samples)
        {
            int transitions = 0;
            short? previous = null;

            foreach (short sample in samples)
            {
                if (previous.HasValue && previous.Value != sample)
                    transitions++;

                previous = sample;
            }

            return transitions;
        }
    }
}
