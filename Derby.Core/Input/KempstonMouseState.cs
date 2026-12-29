namespace Derby.Input;

/// <summary>The read-only Kempston mouse registers, captured by value in Quick States.</summary>
internal readonly record struct KempstonMouseState(bool Enabled, byte X, byte Y, SpectrumMouseButtons Buttons)
{
    public KempstonMouseState Reset() => new(Enabled, 0, 0, SpectrumMouseButtons.None);

    public KempstonMouseState ReleaseInput() => this with { Buttons = SpectrumMouseButtons.None };

    public KempstonMouseState SetInput(int deltaX, int deltaY, SpectrumMouseButtons buttons) =>
        Enabled ? this with
        {
            X = unchecked((byte)(X + deltaX)),
            Y = unchecked((byte)(Y + deltaY)),
            Buttons = buttons & (SpectrumMouseButtons.Left | SpectrumMouseButtons.Right)
        } : this;

    public bool TryRead(ushort port, out byte value)
    {
        if (Enabled)
        {
            switch (port)
            {
                case 0xFBDF:
                    value = X;
                    return true;
                case 0xFFDF:
                    value = Y;
                    return true;
                case 0xFADF:
                    value = unchecked((byte)~(byte)Buttons);
                    return true;
            }
        }
        value = 0;
        return false;
    }
}
