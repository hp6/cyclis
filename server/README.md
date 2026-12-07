# Cyclis world scores

A Cloudflare Worker (`src/index.js`) with a D1 database: the world top 10.

    GET  /v1/scores   the list, best first
    POST /v1/scores   { board, name, score, rings, pieces, seconds }: kept if it makes the top 10

`src/rules.js` turns away games the rules cannot produce (the score must add up from pieces and rings,
enough pieces for the rings, not more pieces than the time allows). It does not replay games, so a
careful cheater can still post a believable score. One address may post 6 games in 10 minutes;
addresses are stored only as salted hashes, for a day. When the rules change, raise `BOARD` here and
`Tuning.ScoreBoard` in the game, and the list starts over.

## Develop

    npm install
    npm test                                                  # the score checks
    npx wrangler d1 migrations apply cyclis-scores --local    # once
    npx wrangler dev --port 8787                              # local server, local database (.wrangler/)

Point the game at it: desktop `CYCLIS_SCORES=http://127.0.0.1:8787 dotnet run --project src/Cyclis.Desktop`,
web `http://localhost:5259/?scores=http://127.0.0.1:8787` (the address is only read on localhost).
`.dev.vars` holds a salt for local use only.

## Deploy

    npx wrangler login                                        # once, in a browser
    npx wrangler d1 create cyclis-scores                      # once: put the database_id into wrangler.toml
    npx wrangler d1 migrations apply cyclis-scores --remote
    openssl rand -hex 32 | npx wrangler secret put SALT       # once
    npx wrangler deploy

Then set `WorldScores.Address` in `src/Cyclis.Game/WorldScores.cs` to the address `deploy` prints and build the game again.
