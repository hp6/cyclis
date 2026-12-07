// Top scores and the player's name in this browser. Storage can be blocked (private windows): the game then goes on without it.
window.cyclisScores = {
    load(key) { try { return localStorage.getItem("cyclis." + key); } catch { return null; } },
    save(key, text) { try { localStorage.setItem("cyclis." + key, text); } catch (e) { console.warn("Not saved:", e.message); } },
    // Only while developing on this machine: ?scores=http://127.0.0.1:8787 uses a local score server.
    server() {
        const local = /^(localhost|127\.0\.0\.1)$/.test(location.hostname);
        return local ? new URLSearchParams(location.search).get("scores") : null;
    }
};
