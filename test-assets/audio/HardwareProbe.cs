using Derby;
using Derby.Audio;
using Derby.Tape;

internal static class HardwareProbe
{
    public static void Run(string path, string roms, string output)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        if (name is not ("beeper-48" or "mix-128" or "live-ay-128"))
            throw new ArgumentException("Select one of the packaged audio tapes.", nameof(path));

        bool beeperOnly = name == "beeper-48";
        var machine = new SpectrumMachine(roms);
        machine.Reset(beeperOnly ? SpectrumMachineModel.Spectrum48K : SpectrumMachineModel.Spectrum128K);
        TapLoader.LoadWithPolicy(machine, path);
        machine.SetAudioFrameCaptureEnabled(true);
        const uint sampleRate = 48000;
        var mixer = new MixedSampleGenerator(sampleRate);
        var speaker = new List<(long TState, bool High)>();
        var ay = new List<(long TState, byte Register, byte Value)>();
        var samples = new List<short>();
        long cycles = 0;
        int frames = 0;
        for (int i = 0; i < 5000 && frames < 16; i++)
        {
            bool capture = !machine.HasMountedTape && machine.Cpu.Regs.PC >= 0x8000;
            machine.ExecuteFrame();
            while (machine.TryDequeueCompletedAudioFrame(out var frame))
            {
                if (!capture)
                    continue;

                speaker.AddRange(frame.BeeperEvents.Select(e => (cycles + e.TStateOffset, e.SpeakerHigh)));
                ay.AddRange(frame.AyWrites.Select(e => (cycles + e.TState, e.Register, e.Value)));
                samples.AddRange(mixer.GenerateFrameSamples(frame));
                cycles += frame.FrameTStates;
                frames++;
            }
        }

        Require(frames == 16, "The tape did not reach the running diagnostic.");
        Require(samples.Count == cycles * sampleRate / machine.CurrentCpuClockHz, "PCM sample count differs.");
        Require(samples.All(s => s is not (short.MinValue or short.MaxValue)), "PCM clipped.");
        if (beeperOnly)
        {
            Require(ay.Count == 0, "Unexpected AY writes on stock 48K.");
            var widths = speaker.Zip(speaker.Skip(1), (a, b) => (a.High, Width: b.TState - a.TState))
                .Where(pair => pair.High).Select(pair => pair.Width).Distinct().Order().ToArray();
            Require(widths.SequenceEqual(new long[] { 18, 36 }), $"Unexpected pulse widths: {string.Join(", ", widths)}.");
        }
        else if (name == "mix-128")
        {
            var volumes = ay.Where(e => e.Register is >= 8 and <= 10).Select(e => e.Value).ToArray();
            byte[] expected = [0, 0, 0, 0, 0, 0, 15, 0, 0, 15, 0, 0, 15, 15, 15, 15, 15, 15];
            Require(Enumerable.Range(0, expected.Length).Any(offset =>
                volumes.Skip(offset).Take(expected.Length).SequenceEqual(expected)), "Missing mix segments.");
            Require(speaker.Count > 144 && samples.Max() == 29040 && samples.Min() == -6000, "Unexpected mix output.");
        }
        else
        {
            var periods = ay.Where(e => e.Register == 0).ToArray();
            var tone = periods.Zip(periods.Skip(1), (a, b) => (a, b))
                .Where(p => p.a.Value == 13 && p.b.Value == 7)
                .Select(p => p.b.TState - p.a.TState).Distinct().Order().ToArray();
            var shapes = ay.Where(e => e.Register == 13).ToArray();
            var envelope = shapes.Zip(shapes.Skip(1), (a, b) => b.TState - a.TState)
                .Where(gap => gap < 600).Distinct().Order().ToArray();
            Require(shapes.All(e => e.Value == 10), "Unexpected envelope shape.");
            Require(tone.SequenceEqual(new long[] { 376, 380, 384, 388 }), $"Unexpected tone write gaps: {string.Join(", ", tone)}.");
            Require(envelope.SequenceEqual(new long[] { 480, 484, 488, 492 }), $"Unexpected envelope write gaps: {string.Join(", ", envelope)}.");
        }

        Directory.CreateDirectory(output);
        File.WriteAllLines(Path.Combine(output, name + "-events.csv"),
            new[] { "tstate,source,register,value" }.Concat(
                speaker.Select(e => (e.TState, Row: $"{e.TState},speaker,,{(e.High ? 1 : 0)}"))
                .Concat(ay.Select(e => (e.TState, Row: $"{e.TState},ay,{e.Register},{e.Value}")))
                .OrderBy(e => e.TState).Select(e => e.Row)));
        using var wav = new BinaryWriter(File.Create(Path.Combine(output, name + ".wav")));
        wav.Write("RIFF"u8);
        wav.Write(36 + samples.Count * 2);
        wav.Write("WAVEfmt "u8);
        wav.Write(16);
        wav.Write((short)1);
        wav.Write((short)1);
        wav.Write(sampleRate);
        wav.Write(sampleRate * 2);
        wav.Write((short)2);
        wav.Write((short)16);
        wav.Write("data"u8);
        wav.Write(samples.Count * 2);
        foreach (short sample in samples)
            wav.Write(sample);

        Console.WriteLine($"{name}: {frames} frames, {speaker.Count} speaker edges, {ay.Count} AY writes, " +
            $"{samples.Count} samples, PCM range {samples.Min()}..{samples.Max()}, no clipping");
    }

    private static void Require(bool condition, string reason)
    {
        if (!condition)
            throw new InvalidOperationException(reason);
    }
}
