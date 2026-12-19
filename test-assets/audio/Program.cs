using System.Reflection;
using Derby.Audio;

if (args.Length == 4 && args[0] == "hardware")
{
    HardwareProbe.Run(args[1], args[2], args[3]);
    return;
}

if (args.Length != 1)
    throw new ArgumentException("Usage: AyTrace <writes.txt> | hardware <tape> <rom-dir> <output-dir>");

const int cpuClock = 3_584_000;
const int tickTStates = 16;
const int traceTicks = 800;
var writes = File.ReadLines(args[0]).Select(line =>
{
    var fields = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    return new AyRegisterWrite(int.Parse(fields[0]), byte.Parse(fields[1]), byte.Parse(fields[2]));
}).ToArray();

var generator = new AySampleGenerator(cpuClock / tickTStates);
var registers = new byte[16];
const BindingFlags instancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;
var tone = (bool[])typeof(AySampleGenerator).GetField("toneOutputs", instancePrivate)!.GetValue(generator)!;
var noise = typeof(AySampleGenerator).GetField("noiseShiftRegister", instancePrivate)!;
var envelope = typeof(AySampleGenerator).GetMethod("GetCurrentEnvelopeLevel", instancePrivate)!
    .CreateDelegate<Func<int>>(generator);

Console.WriteLine("tick,tstate,tone_a,noise_lfsr,envelope");
int next = 0;
for (int tick = 0; tick < traceTicks; tick++)
{
    int tstate = tick * tickTStates;
    var initial = new AyAudioState(registers);
    var frameWrites = new List<AyRegisterWrite>();
    // Each diagnostic frame produces one sample and advances eight AY clocks.
    while (next < writes.Length && writes[next].TState < tstate + tickTStates)
    {
        var write = writes[next++];
        if (write.TState != tstate)
            throw new ArgumentException("Probe writes must be on an AY/8 boundary.");
        frameWrites.Add(new AyRegisterWrite(0, write.Register, write.Value));
        registers[write.Register] = write.Value;
    }

    generator.GenerateFrameSamples(new AudioFrame(tickTStates, cpuClock, false, false,
        Array.Empty<BeeperEvent>(), new AyAudioState(registers), initial, frameWrites));
    Console.WriteLine($"{tick},{tstate},{(tone[0] ? 1 : 0)},{(uint)noise.GetValue(generator)!},{envelope()}");
}
if (next != writes.Length)
    throw new ArgumentException("There are writes after the trace ends.");
