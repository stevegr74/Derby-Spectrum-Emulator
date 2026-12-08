using System;
using System.IO;
using Xunit;

namespace Derby.Tests
{
    public sealed class EmulationPresentationStateTests
    {
        [Fact]
        public void Capture_ReturnsIndependentScreenCopy()
        {
            string romFolder = CreateRomFolder();
            try
            {
                var machine = new SpectrumMachine(romFolder);
                machine.PokeMemory(0x4000, 0x5A);
                var state = new EmulationPresentationState();

                state.Publish(machine);
                Assert.True(state.TryCapture(out EmulationPresentationSnapshot first));
                first.ScreenBankData[0] = 0x00;

                Assert.True(state.TryCapture(out EmulationPresentationSnapshot second));
                Assert.Equal((byte)0x5A, second.ScreenBankData[0]);
            }
            finally
            {
                Directory.Delete(romFolder, true);
            }
        }

        [Fact]
        public void EmptyState_HasNoCapture()
        {
            var state = new EmulationPresentationState();

            Assert.False(state.HasValue);
            Assert.False(state.TryCapture(out _));
        }

        [Fact]
        public void CaptureAfter_ReturnsEachNewPublicationWithoutRepeatingThePreviousOne()
        {
            string romFolder = CreateRomFolder();
            try
            {
                var machine = new SpectrumMachine(romFolder);
                var state = new EmulationPresentationState();
                long lastVersion = 0;

                foreach (byte phase in new byte[] { 0x55, 0xAA, 0x55, 0xAA })
                {
                    machine.PokeMemory(0x4000, phase);
                    state.Publish(machine, notBefore: 100);

                    Assert.False(state.TryCaptureAfter(lastVersion, out _, now: 99));
                    Assert.True(state.TryCaptureAfter(lastVersion, out var frame, now: 100));
                    Assert.Equal(phase, frame.ScreenBankData[0]);
                    Assert.True(frame.Version > lastVersion);
                    Assert.False(state.TryCaptureAfter(frame.Version, out _));
                    lastVersion = frame.Version;
                }

                // A forced redraw may still use the latest published image.
                Assert.True(state.TryCapture(out var forcedRedraw));
                Assert.Equal(lastVersion, forcedRedraw.Version);
            }
            finally
            {
                Directory.Delete(romFolder, true);
            }
        }

        private static string CreateRomFolder()
        {
            string folder = Path.Combine(Path.GetTempPath(), "SpectrumPresentation-" + Guid.NewGuid());
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "128-0.rom"), new byte[0x4000]);
            File.WriteAllBytes(Path.Combine(folder, "128-1.rom"), new byte[0x4000]);
            return folder;
        }
    }
}
