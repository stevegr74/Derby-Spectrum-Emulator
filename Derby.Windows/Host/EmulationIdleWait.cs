using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Derby
{
    internal sealed class EmulationIdleWait : IDisposable
    {
        private const uint CreateWaitableTimerHighResolution = 0x00000002;
        private const uint TimerModifyStateAndSynchronize = 0x00100002;
        private const long OneMillisecondRelative = -10_000;
        private readonly SafeWaitHandle timer = CreateWaitableTimerEx(
            IntPtr.Zero, IntPtr.Zero, CreateWaitableTimerHighResolution, TimerModifyStateAndSynchronize);

        public void Wait()
        {
            long dueTime = OneMillisecondRelative;
            if (!timer.IsInvalid && SetWaitableTimer(timer, ref dueTime, 0, IntPtr.Zero, IntPtr.Zero, false))
                WaitForSingleObject(timer, 20);
            else
                Thread.Sleep(1);
        }

        public void Dispose() => timer.Dispose();

        [DllImport("kernel32.dll", EntryPoint = "CreateWaitableTimerExW", ExactSpelling = true)]
        private static extern SafeWaitHandle CreateWaitableTimerEx(IntPtr attributes, IntPtr name, uint flags, uint access);

        [DllImport("kernel32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWaitableTimer(
            SafeWaitHandle timer, ref long dueTime, int period, IntPtr callback, IntPtr callbackData,
            [MarshalAs(UnmanagedType.Bool)] bool resume);

        [DllImport("kernel32.dll", ExactSpelling = true)]
        private static extern uint WaitForSingleObject(SafeWaitHandle handle, uint milliseconds);
    }
}
