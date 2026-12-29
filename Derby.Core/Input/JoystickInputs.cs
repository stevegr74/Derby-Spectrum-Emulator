namespace Derby.Input;

/// <summary>Live host input. A neutral controller is distinct from an unassigned one.</summary>
internal sealed class JoystickInputs
{
    private readonly SpectrumJoystickState?[] states =
        new SpectrumJoystickState?[Enum.GetValues<SpectrumJoystickInterface>().Length];

    public void Set(SpectrumJoystickInterface device, SpectrumJoystickState state)
    {
        if (device != SpectrumJoystickInterface.None)
            states[(int)device] = state & SpectrumJoystickState.All;
    }

    public SpectrumJoystickState Get(SpectrumJoystickInterface device) =>
        states[(int)device] ?? SpectrumJoystickState.None;

    public bool IsActive(SpectrumJoystickInterface device) => states[(int)device].HasValue;

    public void Clear() => Array.Clear(states);
}
