using System.Runtime.InteropServices;

namespace Derby.Linux;

internal static partial class Sdl
{
    private const string Library = "libSDL2-2.0.so.0";
    internal const uint InitAudio = 0x10, InitVideo = 0x20;
    internal const uint QuitEvent = 0x100, WindowEvent = 0x200, KeyDown = 0x300, KeyUp = 0x301, DropFile = 0x1000;
    internal const byte FocusLost = 13;
    internal const uint MouseButtonUp = 0x402;
    internal const byte RightMouseButton = 3;
    internal const ushort ShiftModifiers = 0x0003;
    internal const uint WindowResizable = 0x20, WindowHighDpi = 0x2000;
    internal const uint Argb8888 = 0x16362004;
    internal const ushort Signed16LittleEndian = 0x8010, Signed16BigEndian = 0x9010;
    internal const int WindowCentered = 0x2FFF0000, TextureStreaming = 1;

    [StructLayout(LayoutKind.Explicit, Size = 56)]
    internal struct Event
    {
        [FieldOffset(0)] internal uint Type;
        [FieldOffset(8)] internal nint DropPath;
        [FieldOffset(12)] internal byte WindowAction;
        [FieldOffset(13)] internal byte Repeat;
        [FieldOffset(16)] internal int ScanCode;
        [FieldOffset(16)] internal byte MouseButton;
        [FieldOffset(20)] internal int KeyCode;
        [FieldOffset(24)] internal ushort Modifiers;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct AudioSpec
    {
        internal int Frequency;
        internal ushort Format;
        internal byte Channels, Silence;
        internal ushort Samples, Padding;
        internal uint Size;
        internal nint Callback, UserData;
    }

    [LibraryImport(Library)] internal static partial int SDL_Init(uint flags);
    [LibraryImport(Library)] internal static partial void SDL_Quit();
    [LibraryImport(Library)] internal static partial nint SDL_GetError();
    [LibraryImport(Library)] internal static partial nint SDL_malloc(nuint size);
    [LibraryImport(Library)] internal static partial void SDL_free(nint pointer);
    [LibraryImport(Library)] internal static partial int SDL_PollEvent(out Event input);
    [LibraryImport(Library)] internal static partial int SDL_PushEvent(ref Event input);
    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial nint SDL_CreateWindow(string title, int x, int y, int width, int height, uint flags);
    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial void SDL_SetWindowTitle(nint window, string title);
    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int SDL_ShowSimpleMessageBox(uint flags, string title, string message, nint window);
    [LibraryImport(Library)] internal static partial void SDL_DestroyWindow(nint window);
    [LibraryImport(Library)] internal static partial nint SDL_CreateRenderer(nint window, int index, uint flags);
    [LibraryImport(Library)] internal static partial void SDL_DestroyRenderer(nint renderer);
    [LibraryImport(Library)] internal static partial int SDL_RenderSetLogicalSize(nint renderer, int width, int height);
    [LibraryImport(Library)] internal static partial nint SDL_CreateTexture(nint renderer, uint format, int access, int width, int height);
    [LibraryImport(Library)] internal static partial void SDL_DestroyTexture(nint texture);
    [LibraryImport(Library)] internal static partial int SDL_UpdateTexture(nint texture, nint rectangle, nint pixels, int pitch);
    [LibraryImport(Library)] internal static partial int SDL_RenderClear(nint renderer);
    [LibraryImport(Library)] internal static partial int SDL_RenderCopy(nint renderer, nint texture, nint source, nint target);
    [LibraryImport(Library)] internal static partial void SDL_RenderPresent(nint renderer);
    [LibraryImport(Library)] internal static partial uint SDL_OpenAudioDevice(nint name, int capture, in AudioSpec desired, nint obtained, int changes);
    [LibraryImport(Library)] internal static partial void SDL_CloseAudioDevice(uint device);
    [LibraryImport(Library)] internal static partial void SDL_PauseAudioDevice(uint device, int pause);
    [LibraryImport(Library)] internal static partial int SDL_QueueAudio(uint device, nint data, uint length);
    [LibraryImport(Library)] internal static partial uint SDL_GetQueuedAudioSize(uint device);
    [LibraryImport(Library)] internal static partial void SDL_ClearQueuedAudio(uint device);

    internal static string Error => Marshal.PtrToStringUTF8(SDL_GetError()) ?? "Unknown SDL error.";
    internal static void Check(int result)
    {
        if (result < 0)
            throw new InvalidOperationException(Error);
    }
}
