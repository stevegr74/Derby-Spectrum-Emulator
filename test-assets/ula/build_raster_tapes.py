"""Build self-starting TAP diagnostics using only the Python standard library."""

import argparse
from functools import reduce
from operator import xor
from pathlib import Path
from struct import pack


ENTRY = 0x8000
CONTENTION_48 = 14335
CONTENTION_128 = 14361
ATTR_OFFSETS = (-2, -1, 0, 1, 5, -2, 0)
SHADOW_CASES = [(0x00FD, offset) for offset in range(-2, 4)] + [
    (0x7FFD, -4), (0x7FFD, -3)
]


def word(value):
    return pack("<H", value)


def ld_a(value):
    return bytes((0x3E, value))


def write(address):
    return b"\x32" + word(address)  # LD (nn),A: 13T nominal.


def page(port, value):
    return b"\x01" + word(port) + ld_a(value) + b"\xED\x79"  # 29T nominal.


def fill(address, length, value):
    # LD HL,start; LD (HL),value; LD DE,start+1; LD BC,length-1; LDIR.
    return (b"\x21" + word(address) + bytes((0x36, value)) +
            b"\x11" + word(address + 1) + b"\x01" + word(length - 1) + b"\xED\xB0")


def delay(cycles):
    """Emit a fixed-RAM delay; clobbers B and flags, but preserves A."""
    result = bytearray()
    while cycles >= 3340:
        result.extend((0x06, 255, 0x10, 0xFE))  # LD B,255; DJNZ to itself.
        cycles -= 13 * 255 + 2
    if cycles >= 45:
        count = (cycles - 23) // 13
        result.extend((0x06, count, 0x10, 0xFE))
        cycles -= 13 * count + 2
    for ors in range(4):
        remaining = cycles - 7 * ors
        if remaining >= 0 and remaining % 4 == 0:
            return bytes(result) + b"\xF6\x00" * ors + b"\x00" * (remaining // 4)
    raise ValueError(f"Cannot represent {cycles} T-states")


def lock_to_raster(contention, prologue_cycles):
    # IM 2 entry and the vector trampoline cost 19+10T. The read cycle
    # of LD A,($4000) starts 10T into that instruction. For IRQ acceptance
    # phases 0..3 it waits until contention+6, then reads for three T-states.
    return delay(contention + 1 - 29 - 10 - prologue_cycles) + b"\x3A\x00\x40"


def scanline_code(contention, line_period, is_128):
    setup = (page(0x00FD, 0x10) if is_128 else b"")
    setup += fill(0x4000, 0x1800, 0xFF) + fill(0x5800, 0x300, 0)
    handler = bytearray(ld_a(2))
    for row in range(1, len(ATTR_OFFSETS) + 1):
        setup += ld_a(2) + write(0x5801 + row * 32)  # Red reference cell.
        handler.extend(write(0x5800 + row * 32))
    handler.extend(lock_to_raster(contention, 7 + 13 * len(ATTR_OFFSETS)))
    handler.extend(ld_a(5))
    elapsed = contention + 9 + 7
    for row, offset in enumerate(ATTR_OFFSETS, 1):
        y = row * 8 + (1 if row <= 5 else 7)
        fetch = contention + y * line_period + 4
        nominal_end = fetch + offset
        handler.extend(delay(nominal_end - 13 - elapsed))
        handler.extend(write(0x5800 + row * 32))
        # Writes to $5800 hit the 6..1 wait band for offsets -1 through +4.
        elapsed = fetch + 5 if -1 <= offset <= 4 else nominal_end
    return setup, bytes(handler)


def shadow_code():
    setup = (page(0x00FD, 0x10) + fill(0x4000, 0x1800, 0xF0) + fill(0x5800, 0x300, 2) +
             page(0x00FD, 0x17) + fill(0xC000, 0x1800, 0x0F) + fill(0xD800, 0x300, 5) +
             page(0x00FD, 0x10))
    handler = bytearray(lock_to_raster(CONTENTION_128, 0))
    elapsed = CONTENTION_128 + 9

    def switch(at, port, value, wait=0):
        nonlocal elapsed
        handler.extend(delay(at - 29 - elapsed))
        handler.extend(page(port, value))
        elapsed = at + wait

    for row, (port, offset) in enumerate(SHADOW_CASES * 2, 1):
        line = CONTENTION_128 + row * 8 * 228
        from_shadow = row > len(SHADOW_CASES)
        if from_shadow:
            switch(line - 64, 0x00FD, 0x18)
        switch(line + offset + 4, port, 0x10 if from_shadow else 0x18,
               wait=6 if port == 0x7FFD and offset == -3 else 0)
        if not from_shadow:
            switch(line + 64, 0x00FD, 0x10)
    return setup, bytes(handler)


def program(setup, handler):
    # Standalone diagnostic: reset the Spectrum to return to BASIC.
    init = b"\xF3\x31\x00\xB0" + setup  # DI; LD SP,$B000
    init += ld_a(0) + b"\xD3\xFE" + fill(0xB000, 257, 0xB2)
    init += ld_a(0xC3) + write(0xB2B2)
    vector = b"\x22\xB3\xB2"   # LD ($B2B3),HL: trampoline operand.
    arm = b"\x3E\xB0\xED\x47\xED\x5E\xFB\x76\x18\xFD"  # I=$B0; IM 2; EI; HALT loop.
    handler_address = ENTRY + len(init) + 3 + len(vector) + len(arm)
    code = init + b"\x21" + word(handler_address) + vector + arm + handler + b"\xFB\xED\x4D"
    if ENTRY + len(code) >= 0xAFFF:
        raise ValueError("Program overlaps its stack")
    return code


def block(flag, payload):
    body = bytes((flag,)) + payload
    return word(len(body) + 1) + body + bytes((reduce(xor, body),))


def header(kind, name, length, first, second):
    return block(0, bytes((kind,)) + name.encode("ascii").ljust(10) +
                 word(length) + word(first) + word(second))


def basic_number(value):
    return str(value).encode("ascii") + b"\x0E\x00\x00" + word(value) + b"\x00"


def tape(name, code):
    # 10 CLEAR 32767: LOAD "" CODE: RANDOMIZE USR 32768
    line = b"\xFD" + basic_number(ENTRY - 1) + b':\xEF""\xAF:\xF9\xC0' + basic_number(ENTRY) + b"\x0D"
    basic = pack(">H", 10) + word(len(line)) + line
    return (header(0, name, len(basic), 10, len(basic)) + block(0xFF, basic) +
            header(3, name, len(code), ENTRY, 0x8000) + block(0xFF, code))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    cases = [
        ("scanline-48.tap", "Scan48", scanline_code(CONTENTION_48, 224, False)),
        ("scanline-128.tap", "Scan128", scanline_code(CONTENTION_128, 228, True)),
        ("shadow-128.tap", "Shadow128", shadow_code()),
    ]
    for filename, title, parts in cases:
        path = args.output / filename
        path.write_bytes(tape(title, program(*parts)))
        print(path)


if __name__ == "__main__":
    main()
