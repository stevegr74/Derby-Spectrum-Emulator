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


def block(kind, fields, *values):
    return bytes((kind,)) + struct.pack("<" + fields, *values)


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


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    repo = Path(__file__).resolve().parents[2]
    parser.add_argument("--harness", type=Path, default=repo / "Derby.ManualHarness/bin/Release/net10.0/Derby.ManualHarness.dll")
    parser.add_argument("--rate", type=int, default=192_000)
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix="derby-waveforms-") as directory:
        for name, contents in fixtures():
            image = Path(directory) / name
            image.write_bytes(contents)
            audio = image.with_suffix(".wav")
            reference_image = image
            if image.suffix == ".tap":
                # Give tzxplay an explicit standard-speed wrapper around the TAP record.
                reference_image = image.with_suffix(".tzx")
                reference_image.write_bytes(TZX + b"\x10" + struct.pack("<H", 1000) + contents)
            subprocess.run([
                sys.executable, "-c", "from tzxtools.tzxplay import main; main()",
                "-r", str(args.rate), "-c", str(SOURCE_CLOCK), "-o", str(audio), str(reference_image)
            ], check=True)
            rate, length, reference = wav_edges(audio)
            for model in ("48", "128"):
                clock, derby = derby_edges(args.harness.resolve(), image, model, rate, length)
                print(f"{name:23} {model:3}K {compare(rate, length, reference, clock, derby)}", flush=True)
                if name.startswith(("tap-", "tzx-")):
                    pulses = 8063 if "header" in name else 3223
                    suffix = compare_standard_suffix(rate, length, reference, clock, derby, pulses)
                    print(f"{'  from sync 1':23}      {suffix}", flush=True)


if __name__ == "__main__":
    main()
