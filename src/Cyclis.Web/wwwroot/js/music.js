// Background music: one decoded buffer, looped without a gap.
window.cyclisMusic = (() => {
    const volume = 0.8;
    let audio = null, loading = null, started = false, wanted = false, startTime = 0, length = 0;
    let decoded = null, node = null, generation = 0; // a rewind makes a start still loading give up
    // Fetched at once, so it is ready when the player starts a game.
    const file = fetch("music.mp3").then(r => { if (!r.ok) throw new Error("music.mp3: " + r.status); return r.arrayBuffer(); });
    file.catch(e => console.warn("No music:", e.message));

    async function start() {
        const mine = generation;
        decoded = decoded || file.then(bytes => audio.decodeAudioData(bytes.slice(0)));
        const buffer = await decoded;
        if (mine !== generation) return;
        node = audio.createBufferSource();
        const gain = audio.createGain();
        gain.gain.value = volume;
        node.buffer = buffer;
        node.loop = true;
        node.connect(gain).connect(audio.destination);
        node.start();
        startTime = audio.currentTime;
        length = buffer.duration;
        started = true;
    }
    function update() {
        if (!audio) return;
        if (wanted && !document.hidden) audio.resume().catch(() => { }); else audio.suspend().catch(() => { });
    }
    document.addEventListener("visibilitychange", update);
    // Browsers allow sound only from a press or a key. The game handles the press a moment later,
    // so the audio is unlocked here, in the press itself, and stays silent until the game wants music.
    function unlock() {
        if (!audio) audio = new AudioContext();
        if (wanted) update();
        else audio.resume().then(update, () => { });
    }
    for (const type of ["keydown", "pointerdown", "touchend", "click"]) addEventListener(type, unlock, true);
    return {
        set(playing) {
            wanted = playing;
            if (playing && !audio) audio = new AudioContext();
            if (playing && !loading) loading = start().catch(e => console.warn("No music:", e.message));
            update();
        },
        // What is heard now: the sound that was just made still has to reach the speakers.
        // Back to the start: the next set(true) plays the loop from its beginning.
        rewind() {
            generation++;
            if (node) { node.stop(); node.disconnect(); node = null; }
            loading = null;
            started = false;
        },
        position() {
            if (!started || audio.state !== "running") return -1;
            const t = audio.currentTime - startTime - (audio.outputLatency || audio.baseLatency || 0);
            return t < 0 ? -1 : t % length;
        },
        state: () => ({ started, context: audio ? audio.state : "none" })
    };
})();
