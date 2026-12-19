"""Build the self-starting stock 48K and original 128K audio diagnostics."""

import argparse
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "ula"))
from build_raster_tapes import (  # Reuse the TAP wrapper and IM 2 synchronisation.
    CONTENTION_48, ENTRY, delay, ld_a, lock_to_raster, program, tape, word,
)


def ula(value):
    return ld_a(value) + b"\xD3\xFE"


def ay(register, value):
    # LD BC,$FFFD; LD A,reg; OUT (C),A; LD B,$BF; LD A,value; OUT (C),A.
    return bytes((0x01, 0xFD, 0xFF, 0x3E, register, 0xED, 0x79,
                  0x06, 0xBF, 0x3E, value, 0xED, 0x79))


def several(writes):
    return b"".join(ay(register, value) for register, value in writes)


def beeper():
    sync = lock_to_raster(CONTENTION_48, 0)
    wait = delay(69860 - (CONTENTION_48 + 9))
    return program(b"", sync + wait + b"".join(map(ula, (16, 0, 8, 24, 16, 0))))


def repeating(body):
    return b"\xF3" + body + b"\xC3" + word(ENTRY + 1)  # DI; setup and repeat.


# Border colour, number of AY channels, and beeper enable.
MIX_CASES = ((0, 0, 0), (1, 0, 1), (2, 1, 0),
             (3, 1, 1), (4, 3, 0), (5, 3, 1))


def mix():
    common = several(((0, 64), (1, 0), (2, 64), (3, 0), (4, 64), (5, 0), (7, 0x38)))
    segments = bytearray()
    for colour, channels, speaker in MIX_CASES:
        segments.extend(ula(colour))
        segments.extend(several((8 + channel, 15 if channel < channels else 0)
                                for channel in range(3)))
        # The 24-cycle burst has 510T high and 524T low outside contention.
        pulse = ula(colour | (speaker << 4)) + bytes(123) + ula(colour) + bytes(123)
        start = ENTRY + 1 + len(common) + len(segments) + 2
        segments.extend(b"\x16\x18" + pulse + b"\x15\xC2" + word(start))
    return b"\xF3" + common + bytes(segments) + b"\xC3" + word(ENTRY + 1 + len(common))


def live_writes():
    # Vary the separation of the writes by 0, 4, 8 and 12 CPU T-states.
    # The bus trace, not an assumed oscillator reset phase, defines time zero.
    common = several(((1, 0), (7, 0x3E), (9, 0), (10, 0), (11, 3), (12, 0)))
    cases = bytearray()
    for phase in range(4):
        cases.extend(ula(phase + 1))
        cases.extend(several(((1, 0), (8, 15), (0, 13))))
        cases.extend(delay(321) + bytes(phase) + ay(0, 7))
        cases.extend(delay(640))
        cases.extend(ula(phase + 1 + 16))  # Mark the envelope section on the speaker.
        # A slow carrier keeps the tone gate open long enough to inspect the envelope.
        cases.extend(several(((0, 255), (1, 15), (8, 16), (13, 10))))
        cases.extend(delay(425) + bytes(phase) + ay(13, 10))
        cases.extend(delay(1000) + ula(0))
    return repeating(common + bytes(cases))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    for name, title, code in (
        ("beeper-48.tap", "Beeper48", beeper()),
        ("mix-128.tap", "Mix128", mix()),
        ("live-ay-128.tap", "LiveAY128", live_writes()),
    ):
        path = args.output / name
        path.write_bytes(tape(title, code))
        print(path)


if __name__ == "__main__":
    main()
