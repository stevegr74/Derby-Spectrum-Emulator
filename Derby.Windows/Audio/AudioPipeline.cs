using System;

namespace Derby.Audio
{
    public sealed class AudioPipeline : IDisposable
    {
        private readonly MixedSampleGenerator sampleGenerator;
        private readonly IAudioOutput output;
        private readonly double dcTrackingRate;
        private double? dcLevel;
        private bool disposed;

        public AudioPipeline(IAudioOutput output)
        {
            this.output = output ?? throw new ArgumentNullException(nameof(output));
            sampleGenerator = new MixedSampleGenerator(output.SampleRate);
            dcTrackingRate = 1 - Math.Exp(-2 * Math.PI * 10 / output.SampleRate);
        }

        public uint SampleRate => output.SampleRate;

        public void SubmitFrame(AudioFrame frame)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            short[] samples = sampleGenerator.GenerateFrameSamples(frame);
            if (samples.Length == 0)
                return;

            // The Spectrum holds a non-zero speaker level even at rest. Start at
            // that level so opening the device doesn't play a step from silence.
            double baseline = dcLevel ?? samples[0];
            for (int i = 0; i < samples.Length; i++)
            {
                double signal = samples[i] - baseline;
                baseline += dcTrackingRate * signal;
                samples[i] = (short)Math.Clamp(Math.Round(signal), short.MinValue, short.MaxValue);
            }
            dcLevel = baseline;
            output.WriteSamples(samples);
        }

        public void Dispose()
        {
            if (disposed)
                return;

            output.Dispose();
            disposed = true;
        }
    }
}
