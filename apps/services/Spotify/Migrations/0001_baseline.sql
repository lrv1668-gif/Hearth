-- The schema as it stood when migrations moved to DbUp. IF NOT EXISTS, so a database from
-- before then (whose journal is empty) is left as it is.
CREATE TABLE IF NOT EXISTS spotify_tokens (
    id            INTEGER  PRIMARY KEY CHECK (id = 1),
    access_token  TEXT     NOT NULL,
    refresh_token TEXT     NOT NULL,
    expires_at    DATETIME NOT NULL,
    -- The scopes Spotify granted; NULL for logins saved before it was recorded
    scope         TEXT
);

-- A database older than the baseline fails here ("no such column") rather than running
-- without a column: start it once on a build from before DbUp to bring it up to date
SELECT scope FROM spotify_tokens LIMIT 0;
