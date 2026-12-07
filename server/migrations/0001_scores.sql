-- The world top 10. Only games that made the list at the time are kept.
CREATE TABLE scores (
  id INTEGER PRIMARY KEY,
  board TEXT NOT NULL,      -- rules version: a new one starts a new list
  name TEXT NOT NULL,       -- 3 letters or digits
  score INTEGER NOT NULL,
  rings INTEGER NOT NULL,
  pieces INTEGER NOT NULL,
  seconds REAL NOT NULL,
  day TEXT NOT NULL         -- UTC, yyyy-mm-dd
);
CREATE INDEX scores_by_board ON scores (board, score DESC, id);

-- When each sender posted (a salted hash of the address), to limit how often; kept for a day.
CREATE TABLE posts (
  ip TEXT NOT NULL,
  at INTEGER NOT NULL       -- unix seconds
);
CREATE INDEX posts_by_ip ON posts (ip, at);
