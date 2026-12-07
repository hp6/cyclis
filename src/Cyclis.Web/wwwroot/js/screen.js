// Draws with real pixels on dense screens. KNI sizes the canvas from innerWidth and innerHeight, so these
// report drawn pixels; Pages/Index.razor keeps the canvas as large as the window. Must load before Blazor starts.
window.cyclisScreen = (() => {
    const density = () => Math.min(2, Math.max(1, window.devicePixelRatio || 1)); // above 2 only costs speed
    for (const name of ["innerWidth", "innerHeight"]) {
        const real = Object.getOwnPropertyDescriptor(window, name);
        Object.defineProperty(window, name, { configurable: true, get: () => Math.max(1, Math.round(real.get.call(window) * density())) });
    }
    // Moving the window to another screen changes the density, sometimes without a resize.
    let last = density();
    setInterval(() => {
        if (density() === last) return;
        last = density();
        window.dispatchEvent(new Event("resize"));
    }, 500);
    return { density, touch: () => matchMedia("(pointer: coarse)").matches };
})();
