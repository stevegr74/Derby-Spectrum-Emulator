namespace Derby
{
    internal static class SpectrumDisplayPalettes
    {
        internal static SpectrumFrameBuffer CreateSoftColourFrameBuffer() => new(
            [0xFF000000, 0xFF2838C8, 0xFFCC3C22, 0xFFC948BC, 0xFF48B428, 0xFF52C4B1, 0xFFDFC72C, 0xFFC8C8C8],
            [0xFF000000, 0xFF3D50FF, 0xFFFF4938, 0xFFFF72EA, 0xFF5BE62B, 0xFF59E5FF, 0xFFFFE85C, 0xFFFFFFFF]);
    }
}
