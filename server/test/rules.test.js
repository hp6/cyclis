import { test } from "node:test";
import assert from "node:assert/strict";
import { BOARD, checkGame, maxRingBonus } from "../src/rules.js";

const game = (changes) => ({ board: BOARD, name: "ABC", score: 1280, rings: 4, pieces: 48, seconds: 90, ...changes });

test("real games pass", () => {
  assert.equal(checkGame(game()), null); // one clear of four rings at level 1
  assert.equal(checkGame(game({ score: 10, rings: 0, pieces: 1, seconds: 1 })), null);
  // 8 singles: 4 at level 1, 4 at level 2
  assert.equal(checkGame(game({ score: 96 * 10 + 4 * 100 + 4 * 200, rings: 8, pieces: 96 })), null);
});

test("the ring bonus has a ceiling", () => {
  assert.equal(maxRingBonus(4), 800);
  assert.equal(maxRingBonus(8), 800 + 1600);
  assert.equal(checkGame(game({ score: 48 * 10 + 900 })), "score does not match the rings");
});

test("made-up games fail", () => {
  assert.equal(checkGame(game({ board: "0" })), "old version");
  assert.equal(checkGame(game({ name: "ab" })), "name must be 3 letters or digits");
  assert.equal(checkGame(game({ name: "AB<" })), "name must be 3 letters or digits");
  assert.equal(checkGame(game({ score: 0 })), "bad numbers");
  assert.equal(checkGame(game({ score: 1280.5 })), "bad numbers");
  assert.equal(checkGame(game({ seconds: 0 })), "bad time");
  assert.equal(checkGame(game({ pieces: 47, score: 1270 })), "too few pieces for the rings");
  assert.equal(checkGame(game({ seconds: 3 })), "too many pieces for the time");
  assert.equal(checkGame(game({ score: 1290 })), "score does not add up");
  assert.equal(checkGame(game({ score: 48 * 10 })), "score does not match the rings");
  assert.equal(checkGame(null), "not a game");
});
