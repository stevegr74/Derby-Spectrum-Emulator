using System.Diagnostics;
using Xunit;

namespace Derby.Tests
{
    public sealed class WindowsCompositionPacerTests
    {
        private static readonly long Millisecond = Stopwatch.Frequency / 1000;
        private static readonly long Origin = Stopwatch.Frequency;

        [Fact]
        public void Schedule_PicksRefreshFromNominalFrameCadenceDespiteDeliveryJitter()
        {
            var pacer = new WindowsCompositionPacer();
            long first = Schedule(pacer, 10, elapsedMs: 1);
            long second = Schedule(pacer, 11, elapsedMs: 22);
            long third = Schedule(pacer, 12, elapsedMs: 40);

            Assert.InRange(first, Origin + 7 * Millisecond, Origin + 8 * Millisecond);
            Assert.Equal(21 * Millisecond, second - first);
            Assert.Equal(21 * Millisecond, third - second);
        }

        [Fact]
        public void Schedule_FallsBackWhenTheRefreshCannotAccommodateTheFrameCadence()
        {
            var pacer = new WindowsCompositionPacer();
            Assert.Equal(0, pacer.Schedule(10, 20 * Millisecond, Origin + Millisecond,
                Origin, 17 * Millisecond));
        }

        [Fact]
        public void Reset_ReanchorsEvenIfTheNextFrameNumberIsSequential()
        {
            var pacer = new WindowsCompositionPacer();
            Schedule(pacer, 10, elapsedMs: 1);
            pacer.Reset();
            long reanchored = Schedule(pacer, 11, elapsedMs: 17);
            Assert.InRange(reanchored, Origin + 21 * Millisecond, Origin + 22 * Millisecond);
        }

        private static long Schedule(WindowsCompositionPacer pacer, int frame, int elapsedMs) =>
            pacer.Schedule(frame, 20 * Millisecond, Origin + elapsedMs * Millisecond, Origin, 7 * Millisecond);
    }
}
