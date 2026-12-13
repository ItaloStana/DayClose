from __future__ import annotations

from datetime import date, datetime, time


def parse_hm(text: str) -> time:
    parts = text.strip().split(":")
    if len(parts) != 2:
        raise ValueError(f"Horário inválido: {text}")
    h, m = int(parts[0]), int(parts[1])
    return time(hour=h, minute=m)


def hm_to_minutes(t: time) -> int:
    return t.hour * 60 + t.minute


def minutes_to_hm(total: int) -> str:
    if total < 0:
        total = 0
    h, m = divmod(total, 60)
    return f"{h}:{m:02d}"


def punch_hours(
    start: str | None,
    end: str | None,
    lunch_out: str = "12:00",
    lunch_in: str = "13:00",
) -> float | None:
    if not start or not end:
        return None
    s, e = parse_hm(start), parse_hm(end)
    lo, li = parse_hm(lunch_out), parse_hm(lunch_in)
    total = hm_to_minutes(e) - hm_to_minutes(s)
    lunch = max(0, hm_to_minutes(li) - hm_to_minutes(lo))
    total -= lunch
    if total < 0:
        return 0.0
    return round(total / 60.0, 4)


def time_to_excel_fraction(hm: str) -> float:
    t = parse_hm(hm)
    return (t.hour * 60 + t.minute) / (24 * 60)


def hours_to_excel_fraction(hours: float) -> float:
    return hours / 24.0


def closed_at_to_local_date(closed_at: str) -> date:
    """ADO UTC ISO → data local Brasil (UTC-3 fixo)."""
    from datetime import timedelta

    ts = closed_at.replace("Z", "+00:00")
    if "." in ts:
        head, rest = ts.split(".", 1)
        # remove frações de segundo antes do offset
        if "+" in rest:
            _, off = rest.split("+", 1)
            ts = f"{head}+{off}"
        elif "-" in rest[1:]:  # offset negativo raro
            parts = rest.split("-")
            ts = f"{head}-{'-'.join(parts[1:])}"
    dt = datetime.fromisoformat(ts)
    local = dt - timedelta(hours=3)
    return local.date()