-- The schema as it stood when migrations moved to DbUp. IF NOT EXISTS, so a database from
-- before then (whose journal is empty) is left as it is; the column order is the one its
-- ALTER TABLEs left behind.
CREATE TABLE IF NOT EXISTS lu_tasks (
    id                  INTEGER  PRIMARY KEY AUTOINCREMENT,
    title               TEXT     NOT NULL,
    done                INTEGER  NOT NULL DEFAULT 0,
    due_date            DATETIME NULL,
    due_time            TEXT     NULL,
    created_at          DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    description         TEXT     NULL,
    assignee            TEXT     NULL,
    recurrence_unit     TEXT     NULL,
    recurrence_interval INTEGER  NULL,
    recurrence_days     TEXT     NULL,
    series_id           INTEGER  NULL,
    recurrence_end_date DATETIME NULL,
    is_countdown        BIT      NOT NULL DEFAULT 0
);

-- Every List() looks series up by id (the horizon extension, and its duplicate check
-- per date), and a daily series adds a row a day for good
CREATE INDEX IF NOT EXISTS ix_lu_tasks_series ON lu_tasks (series_id, due_date);

-- A database older than the baseline fails here ("no such column") rather than running
-- without a column: start it once on a build from before DbUp to bring it up to date
SELECT description, assignee, recurrence_unit, recurrence_interval, recurrence_days,
       series_id, recurrence_end_date, is_countdown
FROM lu_tasks LIMIT 0;
