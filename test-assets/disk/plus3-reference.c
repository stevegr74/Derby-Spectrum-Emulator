/* Optional trace runner. Supply the pinned independent upd765.h described in README.md. */
#include <stdbool.h>
#include <stdint.h>
#include <stdio.h>

#define CHIPS_IMPL
#include "upd765.h"

static unsigned offset, id_cursor, marker;
static bool ready = true;

static int seek_track(int drive, int track, void *user)
{
    (void)drive; (void)track; (void)user;
    return UPD765_RESULT_SUCCESS;
}

static int seek_sector(int drive, int side, upd765_sectorinfo_t *id, void *user)
{
    (void)user;
    if (!ready || drive != 0)
        return UPD765_RESULT_NOT_READY;
    if (side != 0 || id->c != 0 || id->h != 0 || id->n != 2 ||
        (id->r != 0xC3 && id->r != 0xC1))
        return UPD765_RESULT_NOT_FOUND;
    marker = id->r == 0xC3 ? 0xA5 : 0x5A;
    offset = 0;
    return UPD765_RESULT_SUCCESS;
}

static int read_byte(int drive, int side, void *user, uint8_t *out)
{
    (void)drive; (void)side; (void)user;
    *out = (uint8_t)(marker ^ offset++);
    return offset == 512 ? UPD765_RESULT_END_OF_SECTOR : UPD765_RESULT_SUCCESS;
}

static int read_id(int drive, int side, void *user, upd765_sectorinfo_t *out)
{
    (void)user;
    *out = (upd765_sectorinfo_t){0};
    if (!ready || drive != 0)
        return UPD765_RESULT_NOT_READY;
    if (side != 0)
        return UPD765_RESULT_NOT_FOUND;
    out->r = id_cursor++ % 2 == 0 ? 0xC3 : 0xC1;
    out->n = 2;
    return UPD765_RESULT_SUCCESS;
}

static void drive_info(int drive, void *user, upd765_driveinfo_t *out)
{
    (void)user;
    *out = (upd765_driveinfo_t){ .sides = 1, .ready = ready && drive == 0, .write_protected = true };
}

static uint8_t bus_read(upd765_t *fdc, bool data)
{
    return UPD765_GET_DATA(upd765_iorq(fdc, UPD765_CS | UPD765_RD | (data ? UPD765_A0 : 0)));
}

static void trace(const char *name, const uint8_t *command, int length)
{
    const upd765_desc_t desc = { .seektrack_cb = seek_track, .seeksector_cb = seek_sector,
        .read_cb = read_byte, .trackinfo_cb = read_id, .driveinfo_cb = drive_info };
    upd765_t fdc;
    upd765_init(&fdc, &desc);
    printf("%s msr:", name);
    for (int i = 0; i < length; i++) {
        printf(" %02X", bus_read(&fdc, false));
        uint64_t pins = UPD765_CS | UPD765_WR | UPD765_A0;
        UPD765_SET_DATA(pins, command[i]);
        upd765_iorq(&fdc, pins);
    }

    unsigned count = 0;
    uint32_t hash = 2166136261u;
    uint8_t status = bus_read(&fdc, false);
    printf(" -> %02X", status);
    while ((status & 0xE0) == 0xE0 && count < 512) {
        hash = (hash ^ bus_read(&fdc, true)) * 16777619u;
        count++;
        status = bus_read(&fdc, false);
    }
    printf(" -> %02X bytes=%u fnv=%08X result:", status, count, hash);
    for (int i = 0; i < 7 && (status & 0xC0) == 0xC0; i++) {
        printf(" %02X", bus_read(&fdc, true));
        status = bus_read(&fdc, false);
    }
    printf(" -> %02X\n", status);
}

int main(void)
{
    trace("read-id-first", (uint8_t[]){0x4A, 0}, 2);
    trace("read-id-next", (uint8_t[]){0x4A, 0}, 2);
    trace("read-id-empty-head", (uint8_t[]){0x4A, 4}, 2);
    trace("read-data", (uint8_t[]){0x46, 0, 0, 0, 0xC3, 2, 0xC3, 0x2A, 0xFF}, 9);
    trace("missing-sector", (uint8_t[]){0x46, 0, 0, 0, 0xC2, 2, 0xC2, 0x2A, 0xFF}, 9);
    trace("wrong-cylinder", (uint8_t[]){0x46, 0, 1, 0, 0xC3, 2, 0xC3, 0x2A, 0xFF}, 9);
    ready = false;
    trace("not-ready", (uint8_t[]){0x46, 0, 0, 0, 0xC3, 2, 0xC3, 0x2A, 0xFF}, 9);
    return 0;
}
