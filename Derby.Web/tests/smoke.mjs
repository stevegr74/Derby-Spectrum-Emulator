import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { basename } from "node:path";
import { chromium } from "playwright";

const url = process.env.DERBY_WEB_URL ?? "http://127.0.0.1:8767/";
const channel = process.env.DERBY_BROWSER_CHANNEL;
const browser = await chromium.launch(channel ? { channel } : {});
const screen = '#display';
const errors = [];
const requests = [];

// A stock 48K snapshot whose program writes red to the border and toggles the beeper.
const snapshot = Buffer.alloc(27 + 49152);
snapshot.writeUInt16LE(0xfffc, 23);
snapshot.writeUInt16LE(0x8000, 27 + 0xbffc);
Buffer.from([0x3e, 0x02, 0xd3, 0xfe, 0x3e, 0x12, 0xd3, 0xfe, 0xc3, 0x00, 0x80])
    .copy(snapshot, 27 + 0x4000);
const aySnapshot = Buffer.alloc(snapshot.length + 4 + 5 * 16384);
aySnapshot.writeUInt16LE(0xfffc, 23);
aySnapshot.writeUInt16LE(0x8000, snapshot.length);
const ayProgram = [];
for (const [register, value] of [[0, 0x20], [1, 1], [7, 0x3e], [8, 0x0f]]) {
    // LD BC,FFFD; LD A,register; OUT (C),A; LD B,BF; LD A,value; OUT (C),A
    ayProgram.push(0x01, 0xfd, 0xff, 0x3e, register, 0xed, 0x79, 0x06, 0xbf, 0x3e, value, 0xed, 0x79);
}
ayProgram.push(0x76);
Buffer.from(ayProgram).copy(aySnapshot, 27 + 0x4000);
const tape = Buffer.from([3, 0, 255, 1, 254]);
const fixture = (name, buffer) => ({ name, mimeType: "application/octet-stream", buffer });
const rom = readFileSync(new URL("../../ROMs/48.rom", import.meta.url));
// Line 10: PRINT "WEB"
const basic = Buffer.from([0, 10, 7, 0, 0xf5, 0x22, 0x57, 0x45, 0x42, 0x22, 0x0d]);
const header = Buffer.alloc(17);
header.write("WEB TEST  ", 1);
header.writeUInt16LE(basic.length, 11);
header.writeUInt16LE(10, 13);
header.writeUInt16LE(basic.length, 15);
function record(flag, payload) {
    const length = Buffer.alloc(2);
    length.writeUInt16LE(payload.length + 2);
    return Buffer.concat([length, Buffer.from([flag]), payload, Buffer.from([payload.reduce((xor, b) => xor ^ b, flag)])]);
}
const basicTap = Buffer.concat([record(0, header), record(255, basic)]);

try {
    const page = await browser.newPage({ viewport: { width: 1140, height: 950 } });
    page.on("pageerror", problem => errors.push(problem.message));
    page.on("request", request => requests.push([request.method(), request.url()]));
    await page.addInitScript(() => {
        window.audibleBuffers = 0;
        const start = AudioBufferSourceNode.prototype.start;
        AudioBufferSourceNode.prototype.start = function (...args) {
            if (this.buffer?.getChannelData(0).some(sample => sample !== 0)) window.audibleBuffers++;
            return start.apply(this, args);
        };
    });

    async function contains(selector, text) {
        await page.waitForFunction(([selector, text]) =>
            document.querySelector(selector).textContent.includes(text), [selector, text]);
    }

    async function choose(button, media) {
        const opened = page.waitForEvent("filechooser");
        await page.locator(button).click();
        await (await opened).setFiles(media);
    }

    const pixels = (x, y, width, height) => page.locator(screen).evaluate(
        (canvas, bounds) => Array.from(canvas.getContext("2d").getImageData(...bounds).data),
        [x, y, width, height]);

    async function basicPrinted(character, line, column = 0, target = page) {
        const offset = 0x3c00 + character.charCodeAt(0) * 8;
        const glyph = Array.from(rom.subarray(offset, offset + 8));
        await target.waitForFunction(({ x, y, glyph }) => {
            const context = document.querySelector("#display").getContext("2d");
            const pixels = context.getImageData(x, y, 8, 8).data;
            return glyph.every((row, line) => {
                for (let bit = 0; bit < 8; bit++)
                    if ((pixels[(line * 8 + bit) * 4] === 0) !== Boolean(row & (128 >> bit))) return false;
                return true;
            });
        }, { x: 32 + column * 8, y: 24 + line * 8, glyph });
    }

    await page.goto(url);
    await page.waitForFunction(() => document.querySelector("#state").textContent !== "Starting emulator...");
    assert(await page.locator("#error").isHidden(), await page.locator("#error").textContent());
    await contains("#state", "Running / 128K");
    await page.waitForFunction(() => {
        const pixels = document.querySelector("#display").getContext("2d").getImageData(32, 24, 256, 192).data;
        return pixels.some((value, i) => i % 4 === 0 && value === 0 && pixels[i + 1] >= 215 && pixels[i + 2] >= 215);
    });
    await page.locator("#model").selectOption("48");
    await contains("#state", "Running / 48K");
    await basicPrinted("9", 23, 3); // Copyright message at the bottom of the editor.
    // Allow startup to reach the input loop after drawing the copyright line.
    await page.waitForTimeout(500);
    await page.locator(screen).focus();
    for (const key of ["p", "1", "Enter"]) {
        await page.keyboard.press(key, { delay: 120 });
        await page.waitForTimeout(100);
    }
    await basicPrinted("1", 0);
    await page.locator("summary").click();
    for (const key of ["P", "2", "Enter"]) {
        await page.getByRole("button", { name: key, exact: true }).click({ delay: 120 });
        await page.waitForTimeout(100);
    }
    await basicPrinted("2", 1);
    await page.getByRole("button", { name: "Caps Shift", exact: true }).click();
    assert.equal(await page.getByRole("button", { name: "Caps Shift", exact: true }).getAttribute("aria-pressed"), "true");
    await page.getByRole("button", { name: "A", exact: true }).click({ delay: 85 });
    assert.equal(await page.getByRole("button", { name: "Caps Shift", exact: true }).getAttribute("aria-pressed"), "false");
    console.log("Both ROMs boot; physical and on-screen keys print from 48K BASIC.");

    await page.locator("#pause").click();
    await contains("#state", "Paused");
    const beforeInsert = await pixels(32, 32, 32, 24);
    await choose("#insert", fixture("test.tap", tape));
    await contains("#media", "Tape: test.tap");
    await contains("#tape-status", "Stopped");
    assert.deepEqual(await pixels(32, 32, 32, 24), beforeInsert);
    await page.locator("#tape").click();
    await contains("#tape-status", "Playing");
    await page.locator("#tape").click();
    await contains("#tape-status", "Paused");
    await page.locator("#rewind").click();
    await contains("#tape-status", "Stopped");
    await page.locator("#pause").click();
    await contains("#state", "Running");
    console.log("Insert preserves the running game; Play, Pause, Rewind, and machine pause/resume work.");

    await choose("#load", fixture("beeper.sna", snapshot));
    await contains("#media", "beeper.sna");
    await contains("#tape-status", "No tape");
    await page.waitForFunction(() => {
        const [red, green, blue] = document.querySelector("#display").getContext("2d").getImageData(0, 0, 1, 1).data;
        return red > 190 && green === 0 && blue === 0;
    });
    await page.locator("#sound").click();
    await page.waitForFunction(() => window.audibleBuffers > 2);
    await page.locator("#sound").click();
    assert.equal(await page.locator("#sound").getAttribute("aria-pressed"), "false");
    await choose("#load", fixture("bad.sna", Buffer.from([1, 2, 3])));
    await contains("#error", "Unsupported .sna file size");
    await contains("#media", "beeper.sna");
    console.log("48K snapshot executes, produces non-silent beeper audio, and survives a failed load.");

    await choose("#load", fixture("ay.sna", aySnapshot));
    await contains("#state", "Running / 128K");
    const beeperBuffers = await page.evaluate(() => window.audibleBuffers);
    await page.locator("#sound").click();
    await page.waitForFunction(previous => window.audibleBuffers > previous + 2, beeperBuffers);
    await page.locator("#sound").click();
    console.log("128K snapshot executes and produces non-silent AY audio.");

    await page.locator("#model").selectOption("48");
    await choose("#load", fixture("basic.tap", basicTap));
    await contains("#media", "basic.tap");
    await contains("#tape-status", "At end");
    await basicPrinted("W", 0);
    console.log("A BASIC tape auto-loads, prints from its autorun line, and stops at end.");

    for (const path of process.argv.slice(2)) {
        const name = basename(path);
        await choose("#load", path);
        await page.waitForFunction(name => document.querySelector("#media").textContent === name, name);
        if (/\.t(?:ap|zx)$/i.test(name))
            assert(!/No tape/.test(await page.locator("#tape-status").textContent()));
        console.log("Loaded local media:", name);
    }

    await page.setViewportSize({ width: 360, height: 790 });
    assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
    if (process.env.DERBY_WEB_SCREENSHOT) await page.screenshot({ path: process.env.DERBY_WEB_SCREENSHOT, fullPage: true });
    assert.deepEqual(errors, []);
    assert(requests.every(([method, target]) => method === "GET" && new URL(target).origin === new URL(url).origin));
    console.log("No page errors or outbound media requests.");

    for (const [width, height] of [[320, 568], [390, 844], [568, 320], [844, 390], [768, 1024], [1024, 768]]) {
        const touch = await browser.newPage({ viewport: { width, height }, isMobile: true, hasTouch: true });
        try {
            await touch.goto(url);
            await touch.waitForFunction(() => document.querySelector("#state").textContent === "Running / 128K");
            const summary = touch.locator(".keyboard-panel summary");
            const opener = await summary.boundingBox();
            assert(opener && opener.y + opener.height <= height, `Keyboard opener off-screen at ${width}x${height}`);
            await summary.tap();
            const display = await touch.locator(screen).boundingBox();
            const keys = await touch.locator("#keyboard").boundingBox();
            assert(display && keys && display.y >= 0 && display.y + display.height <= height &&
                keys.x >= 0 && keys.x + keys.width <= width && keys.y + keys.height <= height,
            `Display and all keys must fit at ${width}x${height}`);
            assert(width > height ? keys.x >= display.x + display.width : keys.y >= display.y + display.height,
                `Keyboard overlaps the display at ${width}x${height}`);
            assert(await touch.evaluate(() => scrollY === 0 && document.documentElement.scrollWidth <= innerWidth));

            if (width === 320) {
                await touch.locator("#model").selectOption("48");
                await basicPrinted("9", 23, 3, touch);
                await touch.waitForTimeout(500);
                // Start at the top again after selecting the machine below the fold.
                await touch.evaluate(() => scrollTo(0, 0));
                for (const key of ["P", "3", "Enter"]) {
                    await touch.getByRole("button", { name: key, exact: true }).tap();
                    await touch.waitForTimeout(120);
                }
                await basicPrinted("3", 0, 0, touch);
                assert.equal(await touch.evaluate(() => scrollY), 0);
            }
        } finally {
            await touch.close();
        }
    }
    console.log("Display and touch keyboard fit without scrolling in phone and tablet portrait and landscape.");
} finally {
    await browser.close();
}
