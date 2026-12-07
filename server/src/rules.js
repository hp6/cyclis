// What a real game of Cyclis can score. Keep these numbers the same as src/Cyclis.Core/Tuning.cs;
// when the rules change, raise BOARD here and Tuning.ScoreBoard there, and the world list starts over.
export const BOARD = "1";
const PIECE_SCORE = 10;
const RING_SCORE = [0, 100, 300, 500, 800]; // for 1 to 4 rings at once, times the level
const RINGS_PER_LEVEL = 4;
const RING_CELLS = 48; // slots around the board
const PIECE_CELLS = 4;
const MAX_PIECES_PER_SECOND = 12; // hard drops as fast as a finger can press
const MAX_SECONDS = 24 * 60 * 60;

/** The largest ring bonus possible: every ring cleared four at a time, each at the highest level it can have. */
export function maxRingBonus(rings) {
  let bonus = 0;
  for (let i = 0; i < rings; i++) bonus += (RING_SCORE[4] / 4) * (1 + Math.floor(i / RINGS_PER_LEVEL));
  return bonus;
}

const isCount = (n) => Number.isSafeInteger(n) && n >= 0;

/** Returns why a submitted game cannot be real, or null if it could be. */
export function checkGame(game) {
  if (game === null || typeof game !== "object") return "not a game";
  const { board, name, score, rings, pieces, seconds } = game;
  if (board !== BOARD) return "old version";
  if (typeof name !== "string" || !/^[A-Z0-9]{3}$/.test(name)) return "name must be 3 letters or digits";
  if (!isCount(score) || score === 0 || !isCount(rings) || !isCount(pieces)) return "bad numbers";
  if (typeof seconds !== "number" || !Number.isFinite(seconds) || seconds <= 0 || seconds > MAX_SECONDS) return "bad time";
  if (pieces * PIECE_CELLS < rings * RING_CELLS) return "too few pieces for the rings";
  if (pieces > MAX_PIECES_PER_SECOND * seconds + 2) return "too many pieces for the time";
  const bonus = score - PIECE_SCORE * pieces; // the rest of the score comes from rings
  if (bonus % RING_SCORE[1] !== 0) return "score does not add up";
  if (bonus < RING_SCORE[1] * rings || bonus > maxRingBonus(rings)) return "score does not match the rings";
  return null;
}
