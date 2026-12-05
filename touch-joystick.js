const right = 1, left = 2, down = 4, up = 8;
const arrows = new Set(["ArrowRight", "ArrowLeft", "ArrowDown", "ArrowUp"]);
const sectors = [right, right | down, down, left | down, left, left | up, up, right | up];
const fireBit = 16;
const travel = .26;
const deadZone = .23;

export function bindTouchJoystick(apply, canPlay) {
    const mapping = document.getElementById("joystick-mapping");
    const pad = document.getElementById("thumbstick");
    const fire = document.getElementById("joystick-fire");
    const padKeys = new Set();
    let padPointer = null, firePointer = null;
    let direction = 0, firing = false;
    let releaseDirection = false, releaseFire = false;

    function sync() {
        apply(mapping.value, direction | (firing ? fireBit : 0));
        fire.classList.toggle("active", firing);
    }

    function pose(x = 0, y = 0) {
        pad.style.setProperty("--stick-x", `${x}px`);
        pad.style.setProperty("--stick-y", `${y}px`);
        pad.classList.toggle("deflected", x !== 0 || y !== 0);
    }

    function clear() {
        const previousPad = padPointer, previousFire = firePointer;
        padPointer = firePointer = null;
        pad.classList.remove("gripped");
        pose();
        if (previousPad !== null && pad.hasPointerCapture(previousPad)) pad.releasePointerCapture(previousPad);
        if (previousFire !== null && fire.hasPointerCapture(previousFire)) fire.releasePointerCapture(previousFire);
        padKeys.clear();
        direction = 0;
        firing = releaseDirection = releaseFire = false;
        sync();
    }

    function aim(event) {
        const rect = pad.getBoundingClientRect();
        const x = event.clientX - (rect.left + rect.width / 2);
        const y = event.clientY - (rect.top + rect.height / 2);
        const radius = rect.width * travel;
        const distance = Math.hypot(x, y);
        let next = 0;
        if (distance <= radius * deadZone) {
            pose();
        } else {
            const scale = Math.min(1, radius / distance);
            pose(x * scale, y * scale);
            const sector = Math.round(Math.atan2(y, x) / (Math.PI / 4));
            next = sectors[(sector + sectors.length) % sectors.length];
        }
        if (next !== direction) {
            direction = next;
            sync();
        }
    }

    pad.addEventListener("pointerdown", event => {
        if (event.button !== 0 || padPointer !== null || !canPlay()) return;
        event.preventDefault();
        padPointer = event.pointerId;
        releaseDirection = false;
        padKeys.clear();
        pad.classList.add("gripped");
        pad.setPointerCapture(padPointer);
        aim(event);
    });
    pad.addEventListener("pointermove", event => {
        if (event.pointerId === padPointer) aim(event);
    });
    fire.addEventListener("pointerdown", event => {
        if (event.button !== 0 || firePointer !== null || !canPlay()) return;
        event.preventDefault();
        firePointer = event.pointerId;
        releaseFire = false;
        fire.setPointerCapture(firePointer);
        firing = true;
        sync();
    });

    for (const type of ["pointerup", "pointercancel", "lostpointercapture"]) {
        pad.addEventListener(type, event => {
            if (event.pointerId !== padPointer) return;
            padPointer = null;
            pad.classList.remove("gripped");
            pose();
            if (type === "pointerup") releaseDirection = true;
            else { direction = 0; sync(); }
        });
        fire.addEventListener(type, event => {
            if (event.pointerId !== firePointer) return;
            firePointer = null;
            if (type === "pointerup") releaseFire = true;
            else { firing = false; sync(); }
        });
    }

    function aimKeys(event) {
        if (!arrows.has(event.key) || padPointer !== null || !canPlay()) return;
        event.preventDefault();
        if (event.type === "keydown") padKeys.add(event.key);
        else padKeys.delete(event.key);
        const x = Number(padKeys.has("ArrowRight")) - Number(padKeys.has("ArrowLeft"));
        const y = Number(padKeys.has("ArrowDown")) - Number(padKeys.has("ArrowUp"));
        direction = (x < 0 ? left : x > 0 ? right : 0) | (y < 0 ? up : y > 0 ? down : 0);
        const radius = pad.getBoundingClientRect().width * travel / (Math.hypot(x, y) || 1);
        pose(x * radius, y * radius);
        releaseDirection = false;
        sync();
    }
    pad.addEventListener("keydown", aimKeys);
    pad.addEventListener("keyup", aimKeys);
    pad.addEventListener("blur", () => {
        if (padKeys.size) { padKeys.clear(); direction = 0; pose(); sync(); }
    });
    fire.addEventListener("click", event => {
        if (event.detail !== 0 || firePointer !== null || !canPlay()) return;
        firing = releaseFire = true;
        sync();
    });

    mapping.addEventListener("change", clear);
    return {
        clear,
        afterFrame() {
            // A short tap still reaches one complete emulated frame.
            if (!releaseDirection && !releaseFire) return;
            if (releaseDirection) direction = 0;
            if (releaseFire) firing = false;
            releaseDirection = releaseFire = false;
            sync();
        }
    };
}
