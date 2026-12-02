namespace Derby.Linux;

internal sealed class LinuxKeyboard
{
    private const string Matrix = "\0ZXCVASDFGQWERT1234509876POIUY\rLKJH \0MNB";
    private const ulong Caps = 1, Symbol = 1UL << 36;
    private readonly Dictionary<int, Stroke> held = new();
    private ulong active;
    private long frame;

    private readonly record struct Stroke(ulong Mask, long EarliestRelease, bool Released);

    internal void KeyDown(SpectrumMachine machine, int scanCode, int keyCode)
    {
        ulong mask = GetMask(scanCode, keyCode);
        if (mask == 0)
            return;
        held[scanCode] = new Stroke(mask, frame + 1, false);
        Apply(machine);
    }

    internal void KeyUp(SpectrumMachine machine, int scanCode)
    {
        if (!held.TryGetValue(scanCode, out Stroke stroke))
            return;
        if (stroke.EarliestRelease <= frame)
            held.Remove(scanCode);
        else
            held[scanCode] = stroke with { Released = true };
        Apply(machine);
    }

    internal void FrameExecuted(SpectrumMachine machine)
    {
        frame++;
        foreach (var pair in held)
        {
            if (pair.Value.Released && pair.Value.EarliestRelease <= frame)
                held.Remove(pair.Key);
        }
        Apply(machine);
    }

    internal void Clear(SpectrumMachine machine)
    {
        held.Clear();
        active = 0;
        machine.ClearKeyboard();
    }

    private void Apply(SpectrumMachine machine)
    {
        ulong next = 0;
        foreach (Stroke stroke in held.Values)
            next |= stroke.Mask;

        ulong changed = active ^ next;
        while (changed != 0)
        {
            int bit = System.Numerics.BitOperations.TrailingZeroCount(changed);
            machine.SetKey(bit / 5, bit % 5, (next & (1UL << bit)) != 0);
            changed &= changed - 1;
        }
        active = next;
    }

    private static ulong GetMask(int scanCode, int keyCode) => scanCode switch
    {
        225 or 229 => Caps, // Left/right Shift.
        224 or 228 or 226 or 230 => Symbol, // Ctrl and Alt.
        41 => Caps | Key(' '), // Break.
        42 or 76 => Caps | Key('0'),
        43 => Caps | Symbol,
        57 => Caps | Key('2'),
        79 => Caps | Key('8'),
        80 => Caps | Key('5'),
        81 => Caps | Key('6'),
        82 => Caps | Key('7'),
        88 => Key('\r'),
        >= 89 and <= 97 => Key((char)('1' + scanCode - 89)),
        98 => Key('0'),
        _ when keyCode is > 0 and <= 127 => (char)keyCode switch
        {
            ',' => Symbol | Key('N'),
            '.' => Symbol | Key('M'),
            ';' => Symbol | Key('O'),
            '\'' => Symbol | Key('P'),
            '/' => Symbol | Key('V'),
            '-' => Symbol | Key('J'),
            '=' => Symbol | Key('L'),
            _ => Key(char.ToUpperInvariant((char)keyCode))
        },
        _ => 0
    };

    private static ulong Key(char key)
    {
        int index = Matrix.IndexOf(key);
        return index >= 0 ? 1UL << index : 0;
    }
}
