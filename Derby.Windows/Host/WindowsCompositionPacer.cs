using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Derby
{
    internal sealed class WindowsCompositionPacer
    {
        private int lastFrame;
        private double nominalFrameTick;

        public void Reset() => nominalFrameTick = 0;

        public long Schedule(int frame, double framePeriod, long now)
        {
            var timing = new DwmTimingInfo { Size = Marshal.SizeOf<DwmTimingInfo>() };
            if (DwmGetCompositionTimingInfo(IntPtr.Zero, ref timing) < 0)
            {
                Reset();
                return 0;
            }

            return Schedule(frame, framePeriod, now, timing.VerticalBlank, timing.RefreshPeriod);
        }

        internal long Schedule(int frame, double framePeriod, long now, long blank, long refreshPeriod)
        {
            if (blank <= 0 || refreshPeriod < Stopwatch.Frequency / 1000 || refreshPeriod > framePeriod * 0.7 ||
                Math.Abs((double)now - blank) > Stopwatch.Frequency / 2)
            {
                Reset();
                return 0;
            }

            double expected = nominalFrameTick + framePeriod;
            nominalFrameTick = nominalFrameTick == 0 || frame != lastFrame + 1 ||
                Math.Abs(now - expected) > Stopwatch.Frequency / 200 ? now : expected;
            lastFrame = frame;

            // Use the emulated cadence to pick a refresh, then paint early in that refresh interval.
            double ready = nominalFrameTick + Stopwatch.Frequency * 0.002;
            double blankIndex = Math.Ceiling((ready - blank) / refreshPeriod);
            long deadline = (long)(blank + blankIndex * refreshPeriod + Stopwatch.Frequency * 0.0005);
            return deadline > now && deadline - now < framePeriod ? deadline : 0;
        }

        // Native DWM_TIMING_INFO is packed to one byte; only two of its output fields are needed.
        [StructLayout(LayoutKind.Explicit, Size = 292)]
        private struct DwmTimingInfo
        {
            [FieldOffset(0)] public int Size;
            [FieldOffset(12)] public long RefreshPeriod;
            [FieldOffset(28)] public long VerticalBlank;
        }

        [DllImport("dwmapi.dll", ExactSpelling = true)]
        private static extern int DwmGetCompositionTimingInfo(IntPtr window, ref DwmTimingInfo timing);
    }
}
