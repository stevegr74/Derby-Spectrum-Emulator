namespace Derby.Input;

/// <summary>Active-low contribution of Sinclair and Cursor joysticks to a keyboard scan.</summary>
internal static class KeyboardJoysticks
{
    public static byte ReadRow(int row, JoystickInputs inputs)
    {
        if (row is not (3 or 4))
            return 0xFF;

        byte value = 0xFF;
        SpectrumJoystickState cursorState = inputs.Get(SpectrumJoystickInterface.Cursor);
        if (row == 3)
            ClearJoystickKey(ref value, cursorState, SpectrumJoystickState.Left, 4);  // 5
        else if (row == 4)
        {
            ClearJoystickKey(ref value, cursorState, SpectrumJoystickState.Down, 4);  // 6
            ClearJoystickKey(ref value, cursorState, SpectrumJoystickState.Up, 3);    // 7
            ClearJoystickKey(ref value, cursorState, SpectrumJoystickState.Right, 2); // 8
            ClearJoystickKey(ref value, cursorState, SpectrumJoystickState.Fire, 0);  // 0
        }

        SpectrumJoystickState sinclairKeys6To0 = inputs.Get(SpectrumJoystickInterface.SinclairKeys6To0);
        if (row == 4)
        {
            ClearJoystickKey(ref value, sinclairKeys6To0, SpectrumJoystickState.Left, 4);  // 6
            ClearJoystickKey(ref value, sinclairKeys6To0, SpectrumJoystickState.Right, 3); // 7
            ClearJoystickKey(ref value, sinclairKeys6To0, SpectrumJoystickState.Down, 2);  // 8
            ClearJoystickKey(ref value, sinclairKeys6To0, SpectrumJoystickState.Up, 1);    // 9
            ClearJoystickKey(ref value, sinclairKeys6To0, SpectrumJoystickState.Fire, 0);  // 0
        }

        SpectrumJoystickState sinclairKeys1To5 = inputs.Get(SpectrumJoystickInterface.SinclairKeys1To5);
        if (row == 3)
        {
            ClearJoystickKey(ref value, sinclairKeys1To5, SpectrumJoystickState.Left, 0);  // 1
            ClearJoystickKey(ref value, sinclairKeys1To5, SpectrumJoystickState.Right, 1); // 2
            ClearJoystickKey(ref value, sinclairKeys1To5, SpectrumJoystickState.Down, 2);  // 3
            ClearJoystickKey(ref value, sinclairKeys1To5, SpectrumJoystickState.Up, 3);    // 4
            ClearJoystickKey(ref value, sinclairKeys1To5, SpectrumJoystickState.Fire, 4);  // 5
        }

        return value;
    }

    private static void ClearJoystickKey(
        ref byte value,
        SpectrumJoystickState state,
        SpectrumJoystickState control,
        int bit)
    {
        if ((state & control) != 0)
            value = (byte)(value & ~(1 << bit));
    }
}
