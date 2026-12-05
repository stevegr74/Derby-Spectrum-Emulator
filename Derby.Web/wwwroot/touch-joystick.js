const arrows = { ArrowRight: 1, ArrowLeft: 2, ArrowDown: 4, ArrowUp: 8 };
const fireBit = 16;

export function bindTouchJoystick(apply, canPlay) {
    const mapping = document.getElementById("joystick-mapping");
    const pad = document.getElementById("direction-pad");
    const fire = document.getElementById("joystick-fire");
    const indicators = pad.querySelectorAll("[data-direction]");
    const padKeys = new Set();
    let padPointer = null, firePointer = null;
    let direction = 0, firing = false;
    let releaseDirection = false, releaseFire = false;

    function sync() {
        apply(mapping.value, direction | (firing ? fireBit : 0));
        for (const indicator of indicators)
            indicator.classList.toggle("active", Boolean(direction & Number(indicator.dataset.direction)));
        fire.classList.toggle("active", firing);
    }

    function clear() {
        const previousPad = padPointer, previousFire = firePointer;
        padPointer = firePointer = null;
        if (previousPad !== null && pad.hasPointerCapture(previousPad)) pad.releasePointerCapture(previousPad);
        if (previousFire !== null && fire.hasPointerCapture(previousFire)) fire.releasePointerCapture(previousFire);
        padKeys.clear();
        direction = 0;
        firing = releaseDirection = releaseFire = false;
        sync();
    }

    function aim(event) {
        const rect = pad.getBoundingClientRect();
        const x = 2 * (event.clientX - rect.left) / rect.width - 1;
        const y = 2 * (event.clientY - rect.top) / rect.height - 1;
        direction = (x < -.28 ? 2 : x > .28 ? 1 : 0) | (y < -.28 ? 8 : y > .28 ? 4 : 0);
        sync();
    }

    pad.addEventListener("pointerdown", event => {
        if (event.button !== 0 || padPointer !== null || !canPlay()) return;
        event.preventDefault();
        padPointer = event.pointerId;
        releaseDirection = false;
        padKeys.clear();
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
        if (!Object.hasOwn(arrows, event.key) || padPointer !== null || !canPlay()) return;
        event.preventDefault();
        if (event.type === "keydown") padKeys.add(event.key);
        else padKeys.delete(event.key);
        const x = Number(padKeys.has("ArrowRight")) - Number(padKeys.has("ArrowLeft"));
        const y = Number(padKeys.has("ArrowDown")) - Number(padKeys.has("ArrowUp"));
        direction = (x < 0 ? 2 : x > 0 ? 1 : 0) | (y < 0 ? 8 : y > 0 ? 4 : 0);
        releaseDirection = false;
        sync();
    }
    pad.addEventListener("keydown", aimKeys);
    pad.addEventListener("keyup", aimKeys);
    pad.addEventListener("blur", () => {
        if (padKeys.size) { padKeys.clear(); direction = 0; sync(); }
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
