import { bindTouchJoystick } from "./touch-joystick.js";

const byId = id => document.getElementById(id);
const display = byId("display");
const controls = byId("controls");
const model = byId("model");
const file = byId("file");
const state = byId("state");
const tape = byId("tape");
const rewind = byId("rewind");
const sound = byId("sound");
const pause = byId("pause");
const error = byId("error");
const maxMediaBytes = 16 * 1024 * 1024;
const mediaTypes = ".sna,.z80,.szx,.tap,.tzx";

const matrix = "\0ZXCVASDFGQWERT1234509876POIUY\rLKJH \0MNB";
const caps = 0;
const symbol = 36;
const physical = new Map([
    ["ShiftLeft", [caps]], ["ShiftRight", [caps]],
    ["ControlLeft", [symbol]], ["ControlRight", [symbol]],
    ["Escape", [caps, matrix.indexOf(" ")]], ["Backspace", [caps, matrix.indexOf("0")]],
    ["ArrowLeft", [caps, matrix.indexOf("5")]], ["ArrowDown", [caps, matrix.indexOf("6")]],
    ["ArrowUp", [caps, matrix.indexOf("7")]], ["ArrowRight", [caps, matrix.indexOf("8")]],
    ["Space", [matrix.indexOf(" ")]], ["Enter", [matrix.indexOf("\r")]]
]);
for (const key of "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789")
    physical.set((/\d/.test(key) ? "Digit" : "Key") + key, [matrix.indexOf(key)]);
for (const [code, key] of Object.entries({
    Comma: "N", Period: "M", Semicolon: "O", Quote: "P", Slash: "V", Minus: "J", Equal: "L"
}))
    physical.set(code, [symbol, matrix.indexOf(key)]);

let player, context, image, audio, joystick;
let paused = false, busy = false, insert = false, soundOn = false;
let frame = 0, accumulator = 0, previousTime, lastStatus = -Infinity, nextAudio = 0;
const scheduled = new Set();
const held = new Map();
const armed = new Set();
let applied = new Set();
const shiftButtons = new Map();

function showError(problem) {
    error.hidden = !problem;
    error.textContent = problem?.message ?? (problem || "");
}

function syncKeys() {
    const next = new Set([...held.values()].flatMap(stroke => stroke.bits));
    for (const bit of applied)
        if (!next.has(bit)) player.SetKey(bit, false);
    for (const bit of next)
        if (!applied.has(bit)) player.SetKey(bit, true);
    applied = next;
}

function showShifts() {
    for (const [bit, button] of shiftButtons)
        button.setAttribute("aria-pressed", String(armed.has(bit) || applied.has(bit)));
}

function press(id, bits) {
    if (paused || busy || document.hidden || held.has(id)) return;
    held.set(id, { bits: [...bits, ...armed], earliest: frame + 2, released: false });
    armed.clear();
    syncKeys();
    showShifts();
}

function release(id, cancel = false) {
    const stroke = held.get(id);
    if (!stroke) return;
    if (cancel || stroke.earliest <= frame) held.delete(id);
    else stroke.released = true;
    syncKeys();
    showShifts();
}

function clearKeys() {
    held.clear();
    armed.clear();
    syncKeys();
    showShifts();
    joystick?.clear();
}

function makeKeyboard() {
    const named = { " ": "Space", "\r": "Enter", "^": "Caps Shift", "~": "Symbol Shift" };
    for (const row of ["1234567890", "QWERTYUIOP", "ASDFGHJKL\r", "^ZXCVBNM~ "]) {
        const group = document.createElement("div");
        group.className = "key-row";
        for (const key of row) {
            const bit = key === "^" ? caps : key === "~" ? symbol : matrix.indexOf(key);
            const button = document.createElement("button");
            button.type = "button";
            button.textContent = ({ "^": "CS", "~": "SS", "\r": "RET", " ": "SPACE" })[key] ?? key;
            button.setAttribute("aria-label", named[key] ?? key);
            if (bit === caps || bit === symbol) {
                shiftButtons.set(bit, button);
                button.setAttribute("aria-pressed", "false");
                button.addEventListener("click", () => {
                    if (paused || busy) return;
                    if (armed.has(bit)) armed.delete(bit);
                    else armed.add(bit);
                    showShifts();
                });
            } else {
                button.addEventListener("pointerdown", event => {
                    if (event.button !== 0) return;
                    event.preventDefault();
                    button.setPointerCapture(event.pointerId);
                    press(`pointer:${event.pointerId}`, [bit]);
                });
                button.addEventListener("pointerup", event => release(`pointer:${event.pointerId}`));
                button.addEventListener("pointercancel", event => release(`pointer:${event.pointerId}`, true));
                button.addEventListener("click", event => {
                    if (event.detail !== 0) return;
                    const id = `button:${bit}`;
                    press(id, [bit]);
                    release(id);
                });
            }
            group.append(button);
        }
        byId("keyboard").append(group);
    }
}

function stopAudio() {
    for (const source of scheduled) source.stop();
    scheduled.clear();
    nextAudio = 0;
}

function queueAudio(data) {
    if (!data.length || audio.state !== "running") return;
    const now = audio.currentTime;
    if (nextAudio > now + .12) return;
    const pcm = new Int16Array(data.buffer, data.byteOffset, data.byteLength / 2);
    const buffer = audio.createBuffer(1, pcm.length, 44100);
    const samples = buffer.getChannelData(0);
    for (let i = 0; i < samples.length; i++) samples[i] = pcm[i] / 32768;
    const source = audio.createBufferSource();
    source.buffer = buffer;
    source.connect(audio.destination);
    scheduled.add(source);
    source.onended = () => scheduled.delete(source);
    const start = nextAudio < now ? now + .035 : nextAudio;
    source.start(start);
    nextAudio = start + buffer.duration;
}

function render() {
    image.data.set(player.Render());
    context.putImageData(image, 0, 0);
}

function setStatus(element, value) {
    if (element.textContent !== value) element.textContent = value;
}

function refreshStatus() {
    const status = player.TapeStatus();
    setStatus(byId("tape-status"), " / " + status);
    tape.disabled = status === "No tape" || status === "At end";
    rewind.disabled = status === "Playing" || !player.CanRewind();
    setStatus(tape, status === "Playing" ? "Pause tape" : status === "Paused" ? "Resume tape" : "Play tape");
    setStatus(pause, paused ? "Resume" : "Pause");
    setStatus(state, (paused ? "Paused" : "Running") + " / " + player.Model() + "K");
}

function clearClock() {
    accumulator = 0;
    previousTime = undefined;
    stopAudio();
}

function advance(now) {
    if (!paused && !busy && !document.hidden) {
        accumulator += previousTime === undefined ? 0 : Math.min(now - previousTime, 60);
        const duration = player.FrameMilliseconds();
        let stepped = false;
        while (accumulator >= duration) {
            accumulator -= duration;
            const pcm = player.StepFrame(soundOn);
            joystick.afterFrame();
            if (soundOn) queueAudio(pcm);
            frame++;
            for (const [id, stroke] of held)
                if (stroke.released && stroke.earliest <= frame) held.delete(id);
            if (held.size || applied.size) {
                syncKeys();
                showShifts();
            }
            stepped = true;
        }
        if (stepped) render();
    }
    previousTime = now;
    if (now - lastStatus >= 200 && !busy) {
        refreshStatus();
        lastStatus = now;
    }
    requestAnimationFrame(advance);
}

function runUpdate(update) {
    clearKeys();
    clearClock();
    update();
    render();
    refreshStatus();
}

function chooseFile(insertOnly) {
    insert = insertOnly;
    file.accept = insert ? ".tap,.tzx" : mediaTypes;
    file.value = "";
    file.click();
}

async function loadChosenFile() {
    const selected = file.files[0];
    if (!selected || busy) return;
    const insertOnly = insert;
    const modelBefore = player.Model();
    busy = true;
    controls.disabled = true;
    setStatus(state, "Opening file...");
    showError(null);
    try {
        if (selected.size === 0 || selected.size > maxMediaBytes)
            throw new Error("Choose a non-empty file of at most 16 MiB.");
        const bytes = new Uint8Array(await selected.arrayBuffer());
        runUpdate(() => player.Load(selected.name, bytes, insertOnly));
        model.value = String(player.Model());
        setStatus(byId("media"), insertOnly ? "Tape: " + selected.name : selected.name);
        display.focus();
    } catch (problem) {
        showError(problem);
        model.value = String(modelBefore);
    } finally {
        busy = false;
        controls.disabled = false;
        refreshStatus();
    }
}

async function toggleSound() {
    if (soundOn) {
        soundOn = false;
        stopAudio();
        sound.setAttribute("aria-pressed", "false");
        return;
    }
    sound.disabled = true;
    try {
        audio ??= new AudioContext();
        await audio.resume();
        soundOn = true;
        sound.setAttribute("aria-pressed", "true");
        showError(null);
    } catch {
        showError("Sound could not start. Check your browser's audio permissions.");
    } finally {
        sound.disabled = false;
    }
}

function bindControls() {
    const touchSwitches = [byId("show-keyboard"), byId("show-joystick")];
    for (const button of touchSwitches) {
        button.addEventListener("click", () => {
            const open = button.getAttribute("aria-expanded") === "false";
            clearKeys();
            for (const toggle of touchSwitches) {
                const active = toggle === button && open;
                toggle.setAttribute("aria-expanded", String(active));
                for (const id of toggle.getAttribute("aria-controls").split(" "))
                    byId(id).hidden = !active;
            }
        });
    }

    const reset = () => {
        runUpdate(() => player.Reset(Number(model.value)));
        setStatus(byId("media"), "No media loaded");
        showError(null);
        display.focus();
    };
    model.addEventListener("change", reset);
    byId("reset").addEventListener("click", reset);
    byId("load").addEventListener("click", () => chooseFile(false));
    byId("insert").addEventListener("click", () => chooseFile(true));
    file.addEventListener("change", loadChosenFile);
    tape.addEventListener("click", () => { player.ToggleTape(); refreshStatus(); display.focus(); });
    rewind.addEventListener("click", () => { player.Rewind(); refreshStatus(); display.focus(); });
    sound.addEventListener("click", toggleSound);
    pause.addEventListener("click", () => {
        paused = !paused;
        clearKeys();
        clearClock();
        refreshStatus();
        if (!paused) display.focus();
    });

    display.addEventListener("keydown", event => {
        const bits = physical.get(event.code);
        if (!bits || event.metaKey || event.altKey || (event.ctrlKey && ["KeyR", "KeyW", "KeyT", "KeyL"].includes(event.code)))
            return;
        event.preventDefault();
        if (!event.repeat) press(`physical:${event.code}`, bits);
    });
    display.addEventListener("keyup", event => release(`physical:${event.code}`));
    display.addEventListener("blur", clearKeys);
    window.addEventListener("blur", () => { clearKeys(); clearClock(); });
    document.addEventListener("visibilitychange", () => { clearKeys(); clearClock(); });
}

try {
    const { dotnet } = await import("./_framework/dotnet.js");
    const { getAssemblyExports, getConfig, runMain } = await dotnet.create();
    player = (await getAssemblyExports(getConfig().mainAssemblyName)).Derby.Web.Player;
    await runMain();
    display.width = player.FrameWidth();
    display.height = player.FrameHeight();
    context = display.getContext("2d", { alpha: false, willReadFrequently: false });
    image = context.createImageData(display.width, display.height);
    makeKeyboard();
    joystick = bindTouchJoystick((mapping, buttons) => player.SetTouchJoystick(mapping, buttons),
        () => !paused && !busy && !document.hidden);
    bindControls();
    render();
    controls.disabled = false;
    refreshStatus();
    requestAnimationFrame(advance);
} catch (problem) {
    state.textContent = "Unable to start";
    showError(problem);
}
