-- The schema as it stood when migrations moved to DbUp. IF NOT EXISTS, so a database from
-- before then (whose journal is empty) is left as it is.
CREATE TABLE IF NOT EXISTS calendar_tokens (
    provider      TEXT PRIMARY KEY,
    access_token  TEXT NOT NULL,
    refresh_token TEXT NOT NULL,
    expires_at    TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS calendar_ics_feeds (
    id         TEXT PRIMARY KEY,
    name       TEXT NOT NULL,
    url        TEXT NOT NULL,
    created_at TEXT NOT NULL
);

-- Google's items used to be cached in their own table; FusionCache's L2 holds them now
DROP TABLE IF EXISTS calendar_items_cache;
