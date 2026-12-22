using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Derby;

internal sealed unsafe class DxgiFramePresenter : IDisposable
{
    private const uint FrameLatencyWaitableObject = 0x40;
    private const uint Bgra8Unorm = 87;
    private const uint FlipSequential = 3;
    private const uint DoNotWait = 8;
    private const int StillDrawing = unchecked((int)0x887A000A);
    private static readonly Guid DxgiDevice = new("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
    private static readonly Guid DxgiFactory2 = new("50c83a1c-e072-4c48-87b0-3630fa36a6d0");
    private static readonly Guid DxgiSwapChain2 = new("a8be2ac4-199f-4946-b331-79599fb98de7");
    private static readonly Guid D3D11Texture2D = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

    private nint device, context, swapChain;
    private SafeWaitHandle? frameReady;
    private Size size;
    private bool capacityReserved;

    internal int PresentedFrames { get; private set; }
    internal int BusyFrameRequests { get; private set; }

    public DxgiFramePresenter(nint window, Size size)
    {
        nint dxgiDevice = 0, adapter = 0, factory = 0, chain = 0;
        try
        {
            Check(D3D11CreateDevice(0, 1, 0, 0x20, 0, 0, 7, out device, 0, out context));
            dxgiDevice = Query(device, DxgiDevice);
            Check(((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(dxgiDevice, 7))(dxgiDevice, &adapter));
            Guid factoryId = DxgiFactory2;
            Check(((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)Slot(adapter, 6))(adapter, &factoryId, &factory));
            SwapChainDescription desc = new()
            {
                Width = (uint)size.Width, Height = (uint)size.Height,
                Format = Bgra8Unorm, SampleCount = 1, Usage = 0x20,
                BufferCount = 2, SwapEffect = FlipSequential, Flags = FrameLatencyWaitableObject
            };
            Check(((delegate* unmanaged[Stdcall]<nint, nint, nint, SwapChainDescription*, nint, nint, nint*, int>)Slot(factory, 15))(
                factory, device, window, &desc, 0, 0, &chain));
            Check(((delegate* unmanaged[Stdcall]<nint, nint, uint, int>)Slot(factory, 8))(factory, window, 2));
            swapChain = Query(chain, DxgiSwapChain2);
            Check(((delegate* unmanaged[Stdcall]<nint, uint, int>)Slot(swapChain, 31))(swapChain, 1));
            nint waitHandle = ((delegate* unmanaged[Stdcall]<nint, nint>)Slot(swapChain, 33))(swapChain);
            if (waitHandle == 0)
                throw new InvalidOperationException("DXGI did not provide a frame latency handle.");
            frameReady = new SafeWaitHandle(waitHandle, ownsHandle: true);
            this.size = size;
        }
        catch
        {
            Dispose();
            throw;
        }
        finally
        {
            Release(chain);
            Release(factory);
            Release(adapter);
            Release(dxgiDevice);
        }
    }

    public bool TryPresent(Bitmap bitmap)
    {
        if (bitmap.Size != size)
        {
            Size target = bitmap.Size;
            Check(((delegate* unmanaged[Stdcall]<nint, uint, uint, uint, uint, uint, int>)Slot(swapChain, 13))(
                swapChain, 0, (uint)target.Width, (uint)target.Height, 0, FrameLatencyWaitableObject));
            size = target;
        }

        if (!capacityReserved)
        {
            uint ready = WaitForSingleObject(frameReady!, 0);
            if (ready == 258)
            {
                BusyFrameRequests++;
                return false;
            }
            if (ready != 0)
                throw new InvalidOperationException("DXGI frame latency wait failed.");
            capacityReserved = true;
        }

        Guid id = D3D11Texture2D;
        nint texture = 0;
        Check(((delegate* unmanaged[Stdcall]<nint, uint, Guid*, nint*, int>)Slot(swapChain, 9))(swapChain, 0, &id, &texture));
        try
        {
            BitmapData data = bitmap.LockBits(new Rectangle(Point.Empty, size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                if (data.Stride <= 0)
                    throw new InvalidOperationException("DXGI requires a top-down presentation bitmap.");
                ((delegate* unmanaged[Stdcall]<nint, nint, uint, nint, nint, uint, uint, void>)Slot(context, 48))(
                    context, texture, 0, 0, data.Scan0, (uint)data.Stride, 0);
            }
            finally { bitmap.UnlockBits(data); }
        }
        finally { Release(texture); }

        // Sync interval one retains queued frames instead of replacing them.
        int result = ((delegate* unmanaged[Stdcall]<nint, uint, uint, int>)Slot(swapChain, 8))(swapChain, 1, DoNotWait);
        if (result == StillDrawing)
        {
            // No present was queued, so retry without consuming a second readiness signal.
            BusyFrameRequests++;
            return false;
        }
        capacityReserved = false;
        Check(result);
        if (result == 0)
            PresentedFrames++;
        return result == 0;
    }

    public void Dispose()
    {
        frameReady?.Dispose();
        frameReady = null;
        Release(swapChain);
        Release(context);
        Release(device);
        swapChain = context = device = 0;
    }

    private static void Check(int result)
    {
        if (result < 0)
            Marshal.ThrowExceptionForHR(result, new IntPtr(-1));
    }

    private static void* Slot(nint instance, int index) => (*(void***)instance)[index];

    private static nint Query(nint instance, Guid id)
    {
        nint queried = 0;
        Check(((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)Slot(instance, 0))(instance, &id, &queried));
        return queried;
    }

    private static void Release(nint instance)
    {
        if (instance != 0)
            ((delegate* unmanaged[Stdcall]<nint, uint>)Slot(instance, 2))(instance);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SwapChainDescription
    {
        public uint Width, Height, Format, Stereo, SampleCount, SampleQuality, Usage, BufferCount;
        public uint Scaling, SwapEffect, AlphaMode, Flags;
    }

    [DllImport("d3d11.dll", ExactSpelling = true)]
    private static extern int D3D11CreateDevice(nint adapter, uint driverType, nint software, uint flags,
        nint levels, uint levelCount, uint sdkVersion, out nint device, nint selectedLevel, out nint context);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern uint WaitForSingleObject(SafeWaitHandle handle, uint milliseconds);
}
