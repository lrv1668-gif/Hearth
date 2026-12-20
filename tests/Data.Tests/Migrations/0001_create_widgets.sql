-- Test scripts for MigrateTests: no IF NOT EXISTS, so a table already there fails it
CREATE TABLE widgets (
    id   INTEGER PRIMARY KEY AUTOINCREMENT,
    name TEXT    NOT NULL
);
