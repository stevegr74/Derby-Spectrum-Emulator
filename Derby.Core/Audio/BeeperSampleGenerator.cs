using System;
using System.Collections.Generic;

namespace Derby.Audio
{
    public sealed class BeeperSampleGenerator
    {
        private readonly short highAmplitude;
        private readonly short lowAmplitude;

        public BeeperSampleGenerator(uint sampleRate = 44100, short amplitude = 6000)
        {
            if (sampleRate <= 0)
                throw new ArgumentOutOfRangeException(nameof(sampleRate));
            if (amplitude <= 0)
                throw new ArgumentOutOfRangeException(nameof(amplitude));

            SampleRate = sampleRate;
            highAmplitude = amplitude;
            lowAmplitude = (short)-amplitude;
        }

        public uint SampleRate { get; }

        public short[] GenerateFrameSamples(AudioFrame frame)
        {
            int sampleCount = Math.Max(1, (int)Math.Round((double)frame.FrameTStates * SampleRate / frame.CpuClockHz));
            return GenerateFrameSamples(frame, sampleCount);
        }

        internal short[] GenerateFrameSamples(AudioFrame frame, int sampleCount)
        {
            if (frame == null)
                throw new ArgumentNullException(nameof(frame));

            short[] samples = new short[sampleCount];

            bool speakerHigh = frame.InitialSpeakerHigh;
            IReadOnlyList<BeeperEvent> events = frame.BeeperEvents;
            if (events.Count == 0)
            {
                Array.Fill(samples, speakerHigh ? highAmplitude : lowAmplitude);
                return samples;
            }

            int eventIndex = 0;

            for (int sampleIndex = 0; sampleIndex < sampleCount; sampleIndex++)
            {
                int tStateOffset = (int)(((long)sampleIndex * frame.FrameTStates) / sampleCount);

                while (eventIndex < events.Count && events[eventIndex].TStateOffset <= tStateOffset)
                {
                    speakerHigh = events[eventIndex].SpeakerHigh;
                    eventIndex++;
                }

                samples[sampleIndex] = speakerHigh ? highAmplitude : lowAmplitude;
            }

            return samples;
        }
    }
}
