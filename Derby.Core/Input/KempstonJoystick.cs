namespace Derby.Input;

/// <summary>Read-only joystick interface. No controller connected still reads as neutral.</summary>
internal static class KempstonJoystick
{
    public static bool TryRead(ushort port, JoystickInputs inputs, out byte value)
    {
        // Derby decodes the full low byte; the high address lines are ignored.
        if ((port & 0xFF) != 0x1F)
        {
            value = 0;
            return false;
        }

        // SpectrumJoystickState already uses the active-high Kempston bit layout.
        value = (byte)inputs.Get(SpectrumJoystickInterface.Kempston);
        return true;
    }
}
