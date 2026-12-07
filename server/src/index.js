// The world top 10 of Cyclis.
//   GET  /v1/scores  -> { board, scores: [{ name, score, rings, date }] }, best first
//   POST /v1/scores  { board, name, score, rings, pieces, seconds } -> { board, place, scores }
//        place is 1..10, or 0 when the game did not make the list. Only games that make it are kept.
import { BOARD, checkGame } from "./rules.js";

const TOP = 10;
const POSTS_PER_WINDOW = 6; // from one address
const WINDOW_SECONDS = 10 * 60;

const CORS = {
  // Any page may read and send: the checks below do not depend on where the game is hosted.
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Methods": "GET, POST, OPTIONS",
  "Access-Control-Allow-Headers": "Content-Type",
  "Access-Control-Max-Age": "86400",
};

const reply = (body, status = 200) =>
  new Response(JSON.stringify(body), {
    status,
    headers: { ...CORS, "Content-Type": "application/json", "Cache-Control": "no-store" },
  });

async function top(db) {
  const { results } = await db
    .prepare("SELECT name, score, rings, day AS date FROM scores WHERE board = ? ORDER BY score DESC, id LIMIT ?")
    .bind(BOARD, TOP)
    .all();
  return results;
}

// Addresses are kept only as salted hashes, and only for a day, to limit how often one sender can post.
async function sender(request, salt) {
  const ip = request.headers.get("CF-Connecting-IP") ?? "local";
  const hash = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(salt + ip));
  return [...new Uint8Array(hash)].map((b) => b.toString(16).padStart(2, "0")).join("");
}

async function submit(request, env) {
  if (!env.SALT) return reply({ error: "server not set up" }, 500);
  const text = await request.text();
  if (text.length > 1000) return reply({ error: "too long" }, 413);
  let game;
  try {
    game = JSON.parse(text);
  } catch {
    return reply({ error: "not JSON" }, 400);
  }
  const wrong = checkGame(game);
  if (wrong) return reply({ error: wrong }, wrong === "old version" ? 409 : 400);

  const db = env.DB, now = Math.floor(Date.now() / 1000), ip = await sender(request, env.SALT);
  const { recent } = await db
    .prepare("SELECT COUNT(*) AS recent FROM posts WHERE ip = ? AND at > ?")
    .bind(ip, now - WINDOW_SECONDS)
    .first();
  if (recent >= POSTS_PER_WINDOW) return reply({ error: "too many games, try again later" }, 429);
  await db.batch([
    db.prepare("INSERT INTO posts (ip, at) VALUES (?, ?)").bind(ip, now),
    db.prepare("DELETE FROM posts WHERE at < ?").bind(now - 24 * 60 * 60),
  ]);

  // Of two equal scores the older one stays above.
  const { above } = await db
    .prepare("SELECT COUNT(*) AS above FROM scores WHERE board = ? AND score >= ?")
    .bind(BOARD, game.score)
    .first();
  let place = 0;
  if (above < TOP) {
    await db
      .prepare("INSERT INTO scores (board, name, score, rings, pieces, seconds, day) VALUES (?, ?, ?, ?, ?, ?, ?)")
      .bind(BOARD, game.name, game.score, game.rings, game.pieces, game.seconds, new Date().toISOString().slice(0, 10))
      .run();
    place = above + 1;
  }
  return reply({ board: BOARD, place, scores: await top(db) });
}

export default {
  async fetch(request, env) {
    const { pathname } = new URL(request.url);
    if (request.method === "OPTIONS") return new Response(null, { status: 204, headers: CORS });
    if (pathname !== "/v1/scores") return reply({ error: "not found" }, 404);
    try {
      if (request.method === "GET") return reply({ board: BOARD, scores: await top(env.DB) });
      if (request.method === "POST") return await submit(request, env);
      return reply({ error: "method not allowed" }, 405);
    } catch (e) {
      console.error(e);
      return reply({ error: "server error" }, 500);
    }
  },
};
