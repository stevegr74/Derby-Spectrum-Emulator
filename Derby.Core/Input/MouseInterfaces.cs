using Derby.Z80;

namespace Derby.Input;

/// <summary>Routes host input and port access to the one selected Spectrum mouse.</summary>
internal sealed class MouseInterfaces
{
    private readonly AmxMouse amx = new();
    public SpectrumMouseType Type { get; private set; }
    public KempstonMouseState Kempston { get; private set; }
    public AmxMouse.State CaptureAmx() => amx.Capture();

    public void Select(SpectrumMouseType type, Z80Cpu cpu)
    {
        if (Type == type)
            return;
        Reset();
        Connect(type, cpu);
    }

    public void Reset()
    {
        Kempston = Kempston.Reset();
        amx.Reset();
    }

    public void Restore(SpectrumMouseType type, KempstonMouseState saved, AmxMouse.State pio, Z80Cpu cpu)
    {
        // Reconnect without resetting pending motion or a channel waiting for RETI.
        Kempston = saved;
        amx.Restore(pio);
        Connect(type, cpu);
    }

    private void Connect(SpectrumMouseType type, Z80Cpu cpu)
    {
        Type = type;
        Kempston = Kempston with { Enabled = type == SpectrumMouseType.Kempston };
        cpu.HasPeripheralInterrupt = type == SpectrumMouseType.Amx ? () => amx.HasInterrupt : null;
        cpu.AcknowledgePeripheralInterrupt = type == SpectrumMouseType.Amx ? amx.Acknowledge : null;
        cpu.ReturnPeripheralInterrupt = type == SpectrumMouseType.Amx ? amx.ReturnFromInterrupt : null;
    }

    public void ReleaseInput()
    {
        Kempston = Kempston.ReleaseInput();
        amx.ReleaseInput();
    }

    public void SetInput(int dx, int dy, SpectrumMouseButtons buttons)
    {
        if (Type == SpectrumMouseType.Amx)
            amx.SetInput(dx, dy, buttons);
        else
            Kempston = Kempston.SetInput(dx, dy, buttons);
    }

    public bool TryRead(ushort port, out byte value) =>
        Type == SpectrumMouseType.Amx ? amx.TryRead(port, out value) : Kempston.TryRead(port, out value);

    public void WriteControl(ushort port, byte value)
    {
        if (Type == SpectrumMouseType.Amx)
            amx.WriteControl(port, value);
    }
}
