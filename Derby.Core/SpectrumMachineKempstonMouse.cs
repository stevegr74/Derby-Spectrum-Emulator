using Derby.Input;

namespace Derby;

[Flags]
public enum SpectrumMouseButtons : byte
{
    None = 0,
    Right = 1,
    Left = 2,
    Middle = 4
}

public enum SpectrumMouseType : byte
{
    Off,
    Amx,
    Kempston
}

public sealed partial class SpectrumMachine
{
    private readonly MouseInterfaces mouseInterfaces = new();

    public SpectrumMouseType MouseType => mouseInterfaces.Type;
    public bool IsKempstonMouseEnabled => MouseType == SpectrumMouseType.Kempston;

    public void SetMouseType(SpectrumMouseType type) => mouseInterfaces.Select(type, cpu);

    public void ReleaseMouseInput() => mouseInterfaces.ReleaseInput();

    public void UpdateMouse(int deltaX, int deltaY, SpectrumMouseButtons buttons) =>
        mouseInterfaces.SetInput(deltaX, deltaY, buttons);
}
