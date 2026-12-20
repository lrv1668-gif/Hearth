-- The schema as it stood when migrations moved to DbUp. IF NOT EXISTS, so a database from
-- before then (whose journal is empty) is left as it is.
CREATE TABLE IF NOT EXISTS followed_teams (
    league       TEXT    NOT NULL,
    team_id      TEXT    NOT NULL,
    abbreviation TEXT    NOT NULL,
    name         TEXT    NOT NULL,
    short_name   TEXT    NOT NULL,
    logo         TEXT    NULL,
    color        TEXT    NULL,
    position     INTEGER NOT NULL,
    PRIMARY KEY (league, team_id)
);
