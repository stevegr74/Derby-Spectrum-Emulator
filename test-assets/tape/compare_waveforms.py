"""Compare Derby EAR transitions with tzxplay 1.9.5 square-wave WAV output."""

import argparse
from array import array
from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import wave


SOURCE_CLOCK = 3_500_000
TZX = b"ZXTape!\x1a\x01\x14"
MULTIBLOCK_RUNS = (
    ("tone / pulse sequence", (997,) * 4 + (311, 447, 683, 937), 5),
    ("tone / pure data", (683,) * 4 + (937, 937, 683, 683, 937, 937, 683, 683, 937, 937), 7),
    ("pulse sequence / tone", (419, 577, 751, 863) + (911,) * 4, 0),
)
TURBO_RECORDS = (
    # Pilot, sync 1, sync 2, zero, one, pilot count, final bits, pause, payload.
    (997, 311, 447, 683, 937, 6, 5, 0, 0xaf),
    (811, 257, 401, 509, 769, 8, 8, 5, 0x53),
    (719, 283, 457, 557, 863, 10, 3, 7, 0x6f),
    (1091, 373, 541, 617, 971, 12, 4, 0, 0x96),
)


def block(kind, fields, *values):
    return bytes((kind,)) + struct.pack("<" + fields, *values)


def turbo_image(reference_workaround=False):
    records = []
    for pilot, s1, s2, zero, one, count, bits, pause, data in TURBO_RECORDS:
        if reference_workaround:
            count //= 2  # tzxplay 1.9.5 writes two pulses per encoded count.
        records.append(block(0x11, "6HBH", pilot, s1, s2, zero, one, count, bits, pause)
                       + bytes((1, 0, 0, data)))
    return TZX + b"".join(records)


def turbo_pulses(record):
    pilot, s1, s2, zero, one, count, bits, _, data = record
    payload = tuple(width for bit in range(7, 7 - bits, -1)
                    for width in [one if data & (1 << bit) else zero] * 2)
    return (pilot,) * count + (s1, s2) + payload


TURBO_RUNS = (
    ("turbo 1 / turbo 2", turbo_pulses(TURBO_RECORDS[0]) + turbo_pulses(TURBO_RECORDS[1]), 5),
    ("turbo 3", turbo_pulses(TURBO_RECORDS[2]), 7),
    ("turbo 4", turbo_pulses(TURBO_RECORDS[3]), 0),
)


def mixed_image(high, compensate=False):
    # Same partial bytes as MixedRecords_NoPause. Only the WAV input halves the pilot.
    return (TZX + block(0x11, "6HBH", 997, 311, 447, 683, 937, 3 if compensate else 6, 3, 0)
            + bytes((1, 0, 0, 0xbf))
            + block(0x14, "HHBH", 509, 769, 2, 0) + bytes((1, 0, 0, 0x7f))
            + block(0x15, "HHB", 251, 0, 7) + bytes((1, 0, 0, 0xc7 if high else 0x39))
            + block(0x13, "B3H", 3, 419, 577, 751))


def fixtures():
    header = b"\x00\x03WAVEFORM  " + struct.pack("<HHH", 1, 0x8000, 0)
    data = b"\xff\xa5"
    for name, payload in (("header", header), ("data", data)):
        checksum = 0
        for byte in payload:
            checksum ^= byte
        payload += bytes((checksum,))
        yield f"tap-{name}.tap", struct.pack("<H", len(payload)) + payload
        yield f"tzx-{name}.tzx", TZX + block(0x10, "HH", 1000, len(payload)) + payload

    yield "tone.tzx", TZX + block(0x12, "HH", 997, 5)
    yield "sequence.tzx", TZX + block(0x13, "B5H", 5, 311, 447, 683, 937, 1259)
    yield "odd-block-boundary.tzx", (
        TZX + block(0x12, "HH", 997, 3) + block(0x13, "B3H", 3, 311, 447, 683)
    )
    yield "turbo.tzx", TZX + block(0x11, "6HBH", 997, 311, 447, 683, 937, 5, 5, 0) + b"\x01\x00\x00\xaf"
    yield "pure-data.tzx", TZX + block(0x14, "HHBH", 683, 937, 5, 0) + b"\x01\x00\x00\xaf"
    yield "direct.tzx", TZX + block(0x15, "HHB", 251, 0, 7) + b"\x01\x00\x00\x32"
    yield "pause.tzx", (
        TZX + block(0x12, "HH", 997, 3) + block(0x20, "H", 5) + block(0x12, "HH", 683, 4)
    )
    yield "multi-block.tzx", (
        TZX + block(0x12, "HH", 997, 4) + block(0x13, "B4H", 4, 311, 447, 683, 937)
        + block(0x20, "H", 5)
        + block(0x12, "HH", 683, 4)
        + block(0x14, "HHBH", 683, 937, 5, 7) + b"\x01\x00\x00\xaf"
        + block(0x13, "B4H", 4, 419, 577, 751, 863) + block(0x12, "HH", 911, 4)
    )
    yield "consecutive-turbo.tzx", turbo_image()
    yield "mixed-low.tzx", mixed_image(False)
    yield "mixed-high.tzx", mixed_image(True)


def wav_edges(path):
    with wave.open(str(path), "rb") as wav:
        assert (wav.getnchannels(), wav.getsampwidth()) == (1, 2)
        rate, length = wav.getframerate(), wav.getnframes()
        samples = array("h", wav.readframes(length))
    if sys.byteorder != "little":
        samples.byteswap()
    edges = []
    for index, sample in enumerate(samples):
        level = (sample > 0) - (sample < 0)
        if not edges or level != edges[-1][1]:
            edges.append((index, level))
    return rate, length, edges


def derby_edges(harness, image, model, rate, length):
    limit = (length * 3_546_900 + rate - 1) // rate + 1
    result = subprocess.check_output(
        ["dotnet", str(harness), "waveform", str(image), model, str(limit)], text=True
    ).splitlines()
    start = next(i for i, line in enumerate(result) if line.startswith("clock,"))
    clock = int(result[start].split(",")[1])
    edges = [(int(tick), 1 if level == "1" else -1)
             for tick, level in (line.split(",") for line in result[start + 1:])]
    return clock, edges


def compare(rate, length, reference, clock, derby, origin_rounded=False):
    # WAV zero denotes silence, not a third EAR logic level. End the comparison
    # at the first silent sample or the end of the fixture's active waveform.
    active_end = next((index for index, level in reference if level == 0), length)
    reference = [(index, level) for index, level in reference if index < active_end]
    if not reference:
        return "reference starts silent"
    derby = [(tick, level) for tick, level in derby if tick * rate < (active_end - 1) * clock]
    reference = [(index, level) for index, level in reference if index < active_end - 1]
    if not reference or not derby:
        return "no comparable active signal"
    polarity = derby[0][1] * reference[0][1]
    # Up to half a sample from WAV rounding, plus less than 1 ns per pulse
    # from tzxplay's per-pulse integer nanosecond conversion.
    tolerance = (1 if origin_rounded else 0.5) + len(reference) * rate / 1_000_000_000
    paired = [(tick * rate / clock - index, level != ref_level * polarity)
              for (tick, level), (index, ref_level) in zip(derby, reference)]
    first = next((i for i, (error, wrong_level) in enumerate(paired)
                  if abs(error) > tolerance or wrong_level), None)
    status = "match" if first is None and len(derby) == len(reference) else "different"
    prefix = paired if first is None else paired[:first]
    max_delta = max((abs(error) for error, _ in prefix), default=0)
    max_width_delta = max((abs(b[0] - a[0]) for a, b in zip(prefix, prefix[1:])), default=0)
    details = (f"{status}; points Derby/ref {len(derby)}/{len(reference)}; "
               f"matching-prefix max edge/width delta {max_delta:.2f}/{max_width_delta:.2f} samples")
    if first is not None:
        details += f"; first {first}: Derby {derby[first][0]} T, WAV sample {reference[first][0]}"
    if active_end != length:
        details += f"; WAV silence starts at sample {active_end} (remainder not compared)"
    return details


def compare_standard_suffix(rate, length, reference, clock, derby, pilot_pulses):
    # tzxplay 1.9.5 emits the standard pilot in whole pairs, dropping the odd pulse.
    # After reporting that mismatch, independently anchor both streams at sync 1.
    reference = reference[pilot_pulses - 1:]
    derby = derby[pilot_pulses:]
    sample_origin = reference[0][0]
    tick_origin = derby[0][0]
    return compare(
        rate, length - sample_origin,
        [(sample - sample_origin, level) for sample, level in reference], clock,
        [(tick - tick_origin, level) for tick, level in derby], origin_rounded=True,
    )


def active_runs(reference, length):
    active = []
    for sample, level in reference:
        if level:
            active.append((sample, level))
        elif active:
            yield active, sample
            active = []
    if active:
        yield active, length


def compare_multiblock(rate, length, reference, clock, derby, expected_runs=MULTIBLOCK_RUNS):
    runs = list(active_runs(reference, length))
    if len(runs) != len(expected_runs):
        raise ValueError(f"Expected {len(expected_runs)} WAV runs, found {len(runs)}")

    # Absolute timestamps: do not line up each run independently and hide pause drift.
    tick = 0
    source_tick = 0
    pulses_seen = 0
    for (name, pulses, pause_ms), (wav, wav_end) in zip(expected_runs, runs):
        machine_end = tick + (sum(pulses) * clock + SOURCE_CLOCK // 2) // SOURCE_CLOCK
        before = [level for t, level in derby if t <= tick]
        actual = [(tick, before[-1])] + [(t, level) for t, level in derby if tick < t < machine_end]
        tolerance = 0.5 + 3 * rate / clock + (pulses_seen + len(pulses)) * rate / 1_000_000_000
        polarity = actual[0][1] * wav[0][1]
        deltas = [t * rate / clock - index for (t, _), (index, _) in zip(actual, wav)]
        polarities_match = all(level == ref_level * polarity
                              for (_, level), (_, ref_level) in zip(actual, wav))
        expected_start = source_tick * rate / SOURCE_CLOCK
        end_delta = machine_end * rate / clock - wav_end
        matched = (len(actual) == len(wav) == len(pulses)
                   and polarities_match
                   and abs(wav[0][0] - expected_start) <= tolerance
                   and max(map(abs, deltas)) <= tolerance
                   and abs(end_delta) <= tolerance)
        first = (f"{actual[1][0]} T / WAV sample {wav[1][0]}"
                 if len(actual) > 1 and len(wav) > 1 else "missing")
        print(f"  {name}: {'match' if matched else 'different'}; "
              f"points {len(actual)}/{len(wav)}; first edge {first}; "
              f"max edge / run-end delta {max(map(abs, deltas)):.2f}/{abs(end_delta):.2f} samples")
        if pause_ms:
            pause_ticks = (pause_ms * clock + 500) // 1000
            pause_end = machine_end + pause_ticks
            settled = [level for t, level in derby if t <= machine_end][-1] == -1
            held = settled and not any(machine_end < t <= pause_end for t, _ in derby)
            print(f"    {pause_ms} ms pause: EAR {'held low' if held else 'changed'}; "
                  f"start/end {machine_end}/{pause_end} T")
            matched &= held
            tick = pause_end
        else:
            tick = machine_end
        source_tick += sum(pulses) + pause_ms * (SOURCE_CLOCK // 1000)
        pulses_seen += len(pulses)
        if not matched:
            raise ValueError(f"Multi-block comparison differs in {name}")


def render_reference(image, audio, rate):
    subprocess.run([
        sys.executable, "-c", "from tzxtools.tzxplay import main; main()",
        "-r", str(rate), "-c", str(SOURCE_CLOCK), "-o", str(audio), str(image)
    ], check=True)
    return wav_edges(audio)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    repo = Path(__file__).resolve().parents[2]
    parser.add_argument("--harness", type=Path, default=repo / "Derby.ManualHarness/bin/Release/net10.0/Derby.ManualHarness.dll")
    parser.add_argument("--rate", type=int, default=192_000)
    fixture_group = parser.add_mutually_exclusive_group()
    fixture_group.add_argument("--multi-block-only", action="store_true")
    fixture_group.add_argument("--consecutive-turbo-only", action="store_true")
    fixture_group.add_argument("--mixed-only", action="store_true")
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix="derby-waveforms-") as directory:
        for name, contents in fixtures():
            if args.mixed_only and not name.startswith("mixed-"):
                continue
            if args.multi_block_only and name != "multi-block.tzx":
                continue
            if args.consecutive_turbo_only and name != "consecutive-turbo.tzx":
                continue
            image = Path(directory) / name
            image.write_bytes(contents)
            audio = image.with_suffix(".wav")
            reference_image = image
            if image.suffix == ".tap":
                # Give tzxplay an explicit standard-speed wrapper around the TAP record.
                reference_image = image.with_suffix(".tzx")
                reference_image.write_bytes(TZX + b"\x10" + struct.pack("<H", 1000) + contents)
            rate, length, reference = render_reference(reference_image, audio, args.rate)
            if name.startswith("mixed-"):
                adjusted = image.with_stem("mixed-reference")
                adjusted.write_bytes(mixed_image(name == "mixed-high.tzx", compensate=True))
                _, adjusted_length, adjusted_reference = render_reference(
                    adjusted, adjusted.with_suffix(".wav"), args.rate)
            elif name == "consecutive-turbo.tzx":
                adjusted = image.with_stem("consecutive-turbo-tzxplay-reference")
                adjusted.write_bytes(turbo_image(reference_workaround=True))
                _, adjusted_length, adjusted_reference = render_reference(
                    adjusted, adjusted.with_suffix(".wav"), args.rate)
            for model in ("48", "128"):
                clock, derby = derby_edges(args.harness.resolve(), image, model, rate, length)
                if name.startswith("mixed-"):
                    print(f"{name} {model}K: {compare(rate, length, reference, clock, derby)}")
                    print(f"  reference-only pilot compensation: {compare(rate, adjusted_length, adjusted_reference, clock, derby)}")
                    continue
                if name == "multi-block.tzx":
                    print(f"{name:23} {model + 'K':4} ({rate} Hz WAV):")
                    compare_multiblock(rate, length, reference, clock, derby)
                    continue
                if name == "consecutive-turbo.tzx":
                    print(f"{name:23} {model + 'K':4} ({rate} Hz WAV):")
                    print(f"  same TZX: {compare(rate, length, reference, clock, derby)}")
                    print("  reference-only pilot-count compensation:")
                    compare_multiblock(rate, adjusted_length, adjusted_reference, clock, derby, TURBO_RUNS)
                    continue
                print(f"{name:23} {model:3}K {compare(rate, length, reference, clock, derby)}", flush=True)
                if name.startswith(("tap-", "tzx-")):
                    pulses = 8063 if "header" in name else 3223
                    suffix = compare_standard_suffix(rate, length, reference, clock, derby, pulses)
                    print(f"{'  from sync 1':23}      {suffix}", flush=True)


if __name__ == "__main__":
    main()
