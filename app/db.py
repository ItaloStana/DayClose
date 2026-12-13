from __future__ import annotations

import sqlite3
from contextlib import contextmanager
from datetime import date, datetime
from typing import Any

from app.config import DATA_DIR, DB_PATH


def init_db() -> None:
    DATA_DIR.mkdir(parents=True, exist_ok=True)
    with connect() as conn:
        conn.executescript(
            """
            CREATE TABLE IF NOT EXISTS settings (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS days (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                work_date TEXT NOT NULL UNIQUE,
                start_time TEXT,
                end_time TEXT,
                lunch_out TEXT DEFAULT '12:00',
                lunch_in TEXT DEFAULT '13:00',
                status TEXT NOT NULL DEFAULT 'rascunho',
                sharepoint_sent_at TEXT,
                created_at TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS closed_items (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                day_id INTEGER NOT NULL,
                wi_id INTEGER NOT NULL,
                title TEXT NOT NULL,
                work_item_type TEXT NOT NULL,
                completed_work REAL,
                original_estimate REAL,
                closed_at TEXT NOT NULL,
                is_estimativa INTEGER NOT NULL DEFAULT 0,
                changed_by TEXT,
                UNIQUE(day_id, wi_id),
                FOREIGN KEY (day_id) REFERENCES days(id)
            );

            CREATE INDEX IF NOT EXISTS idx_closed_wi ON closed_items(wi_id);
            """
        )


@contextmanager
def connect():
    conn = sqlite3.connect(DB_PATH)
    conn.row_factory = sqlite3.Row
    try:
        yield conn
        conn.commit()
    finally:
        conn.close()


def get_setting(key: str, default: str | None = None) -> str | None:
    with connect() as conn:
        row = conn.execute(
            "SELECT value FROM settings WHERE key = ?", (key,)
        ).fetchone()
        return row["value"] if row else default


def set_setting(key: str, value: str) -> None:
    with connect() as conn:
        conn.execute(
            """
            INSERT INTO settings(key, value) VALUES(?, ?)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value
            """,
            (key, value),
        )


def ensure_day(work_date: date) -> int:
    now = datetime.utcnow().isoformat() + "Z"
    ds = work_date.isoformat()
    with connect() as conn:
        row = conn.execute(
            "SELECT id FROM days WHERE work_date = ?", (ds,)
        ).fetchone()
        if row:
            return int(row["id"])
        cur = conn.execute(
            """
            INSERT INTO days(work_date, status, created_at, updated_at)
            VALUES(?, 'rascunho', ?, ?)
            """,
            (ds, now, now),
        )
        return int(cur.lastrowid)


def get_day_by_date(work_date: date) -> dict[str, Any] | None:
    with connect() as conn:
        row = conn.execute(
            "SELECT * FROM days WHERE work_date = ?", (work_date.isoformat(),)
        ).fetchone()
        return dict(row) if row else None


def get_day(day_id: int) -> dict[str, Any] | None:
    with connect() as conn:
        row = conn.execute("SELECT * FROM days WHERE id = ?", (day_id,)).fetchone()
        return dict(row) if row else None


def update_day_times(
    day_id: int,
    start_time: str | None,
    end_time: str | None,
    lunch_out: str | None = None,
    lunch_in: str | None = None,
) -> None:
    now = datetime.utcnow().isoformat() + "Z"
    with connect() as conn:
        conn.execute(
            """
            UPDATE days SET
                start_time = COALESCE(?, start_time),
                end_time = COALESCE(?, end_time),
                lunch_out = COALESCE(?, lunch_out),
                lunch_in = COALESCE(?, lunch_in),
                updated_at = ?
            WHERE id = ?
            """,
            (start_time, end_time, lunch_out, lunch_in, now, day_id),
        )


def mark_day_sent(day_id: int) -> None:
    now = datetime.utcnow().isoformat() + "Z"
    with connect() as conn:
        conn.execute(
            """
            UPDATE days SET status = 'enviado', sharepoint_sent_at = ?, updated_at = ?
            WHERE id = ?
            """,
            (now, now, day_id),
        )


def list_closed_for_day(day_id: int) -> list[dict[str, Any]]:
    with connect() as conn:
        rows = conn.execute(
            """
            SELECT * FROM closed_items
            WHERE day_id = ?
            ORDER BY closed_at
            """,
            (day_id,),
        ).fetchall()
        return [dict(r) for r in rows]


def upsert_closed_item(
    day_id: int,
    wi_id: int,
    title: str,
    work_item_type: str,
    completed_work: float | None,
    original_estimate: float | None,
    closed_at: str,
    is_estimativa: bool,
    changed_by: str | None,
) -> None:
    with connect() as conn:
        conn.execute(
            """
            INSERT INTO closed_items(
                day_id, wi_id, title, work_item_type, completed_work,
                original_estimate, closed_at, is_estimativa, changed_by
            ) VALUES(?, ?, ?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(day_id, wi_id) DO UPDATE SET
                title = excluded.title,
                work_item_type = excluded.work_item_type,
                completed_work = excluded.completed_work,
                original_estimate = excluded.original_estimate,
                closed_at = excluded.closed_at,
                is_estimativa = excluded.is_estimativa,
                changed_by = excluded.changed_by
            """,
            (
                day_id,
                wi_id,
                title,
                work_item_type,
                completed_work,
                original_estimate,
                closed_at,
                1 if is_estimativa else 0,
                changed_by,
            ),
        )


def wi_already_tracked(wi_id: int) -> bool:
    with connect() as conn:
        row = conn.execute(
            "SELECT 1 FROM closed_items WHERE wi_id = ?", (wi_id,)
        ).fetchone()
        return row is not None