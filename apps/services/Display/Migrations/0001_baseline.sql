-- The schema as it stood when migrations moved to DbUp. IF NOT EXISTS, so a database from
-- before then (whose journal is empty) is left as it is; the column order is the one its
-- ALTER TABLEs left behind.
CREATE TABLE IF NOT EXISTS frame_settings (
    id                     INTEGER  PRIMARY KEY CHECK (id = 1),
    theme                  TEXT     NOT NULL,
    font                   TEXT     NOT NULL,
    orientation            TEXT     NOT NULL,
    left_ids               TEXT     NOT NULL,
    right_ids              TEXT     NOT NULL,
    split                  INTEGER  NOT NULL,
    updated_at             DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ambient_position       TEXT     NOT NULL DEFAULT 'bottom-left',
    photo_source           TEXT     NOT NULL DEFAULT 'unsplash',
    photo_categories       TEXT     NOT NULL DEFAULT '[]',
    width                  INTEGER  NOT NULL DEFAULT 1600,
    height                 INTEGER  NOT NULL DEFAULT 1200,
    photo_ids              TEXT     NOT NULL DEFAULT '[]',
    photo_card             TEXT     NOT NULL DEFAULT 'full',
    countdown_id           INTEGER,
    note_title             TEXT,
    note_body              TEXT,
    photo_interval_minutes INTEGER  NOT NULL DEFAULT 60,
    portrait_rotation      INTEGER  NOT NULL DEFAULT 90,
    text_size              INTEGER  NOT NULL DEFAULT 100,
    dithering              TEXT     NOT NULL DEFAULT 'hearth',
    quiet_start            TEXT,
    quiet_end              TEXT,
    template               TEXT     NOT NULL DEFAULT 'columns',
    slots                  TEXT     NOT NULL DEFAULT '[]',
    guest_title            TEXT,
    guest_network          TEXT,
    guest_password         TEXT,
    guest_security         TEXT     NOT NULL DEFAULT 'WPA',
    guest_notes            TEXT,
    custom_theme           TEXT,
    photo_brightness       INTEGER  NOT NULL DEFAULT 100,
    photo_contrast         INTEGER  NOT NULL DEFAULT 100,
    photo_saturation       INTEGER  NOT NULL DEFAULT 100,
    photo_sources          TEXT     NOT NULL DEFAULT '[]',
    art_categories         TEXT     NOT NULL DEFAULT '[]'
);

CREATE TABLE IF NOT EXISTS home_settings (
    id         INTEGER  PRIMARY KEY CHECK (id = 1),
    latitude   REAL,
    longitude  REAL,
    name       TEXT,
    time_zone  TEXT,
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    units      TEXT     NULL
);

CREATE TABLE IF NOT EXISTS household_settings (
    id          INTEGER  PRIMARY KEY CHECK (id = 1),
    rss_feeds   TEXT     NOT NULL DEFAULT '[]',
    train_stops TEXT     NOT NULL DEFAULT '[]',
    updated_at  DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE IF NOT EXISTS mode_schedule (
    id           INTEGER  PRIMARY KEY CHECK (id = 1),
    default_mode TEXT     NOT NULL,
    rules        TEXT     NOT NULL,
    updated_at   DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE IF NOT EXISTS mode_override (
    id         INTEGER  PRIMARY KEY CHECK (id = 1),
    mode       TEXT     NOT NULL,
    until      TEXT,
    photo_id   TEXT,
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE IF NOT EXISTS frame_palette (
    id         INTEGER  PRIMARY KEY CHECK (id = 1),
    palette    TEXT     NOT NULL,
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- A database older than the baseline fails here ("no such column") rather than running
-- without a column: start it once on a build from before DbUp to bring it up to date
SELECT ambient_position, photo_source, photo_categories, width, height, photo_ids, photo_card,
       countdown_id, note_title, note_body, photo_interval_minutes, portrait_rotation, text_size,
       dithering, quiet_start, quiet_end, template, slots, guest_title, guest_network,
       guest_password, guest_security, guest_notes, custom_theme, photo_brightness,
       photo_contrast, photo_saturation, photo_sources, art_categories
FROM frame_settings LIMIT 0;
SELECT units FROM home_settings LIMIT 0;
