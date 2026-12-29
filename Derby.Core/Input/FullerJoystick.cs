namespace Derby.Input;

/// <summary>Fuller Audio Box joystick input only, not its AY sound chip.</summary>
internal static class FullerJoystick
{
    public static bool TryRead(ushort port, JoystickInputs inputs, out byte value)
    {
        if ((port & 0xFF) != 0x7F || !inputs.IsActive(SpectrumJoystickInterface.Fuller))
        {
            value = 0;
            return false;
        }

        // Active low: F---RLDU. Unconnected lines stay high.
        var state = inputs.Get(SpectrumJoystickInterface.Fuller);
        value = 0xFF;
        if ((state & SpectrumJoystickState.Up) != 0) value &= 0xFE;
        if ((state & SpectrumJoystickState.Down) != 0) value &= 0xFD;
        if ((state & SpectrumJoystickState.Left) != 0) value &= 0xFB;
        if ((state & SpectrumJoystickState.Right) != 0) value &= 0xF7;
        if ((state & SpectrumJoystickState.Fire) != 0) value &= 0x7F;
        return true;
    }
}
