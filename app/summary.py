from __future__ import annotations

from datetime import date
from typing import Any

from app import db
from app.timeutil import minutes_to_hm, punch_hours


def _hm_from_hours(h: float | None) -> str:
    if h is None:
        return "—"
    mins = int(round(h * 60))
    return minutes_to_hm(mins)


def build_daily_summary(work_date: date) -> dict[str, Any]:
    day = db.get_day_by_date(work_date)
    if not day:
        return {
            "work_date": work_date.isoformat(),
            "has_day": False,
            "punch_hours": None,
            "punch_hm": "—",
            "completed_work_sum": 0.0,
            "completed_work_hm": "0:00",
            "gap_hours": None,
            "gap_hm": "—",
            "items": [],
            "suggested_v": "",
            "status": "rascunho",
            "show_summary_banner": False,
        }

    day_id = int(day["id"])
    items = db.list_closed_for_day(day_id)
    ph = punch_hours(
        day.get("start_time"),
        day.get("end_time"),
        day.get("lunch_out") or "12:00",
        day.get("lunch_in") or "13:00",
    )
    cw_sum = sum(
        float(it["completed_work"] or 0)
        for it in items
        if not it["is_estimativa"]
    )
    cw_est = sum(
        float(it["completed_work"] or 0)
        for it in items
        if it["is_estimativa"]
    )

    gap = None if ph is None else round(ph - cw_sum - cw_est, 4)

    ids = [str(it["wi_id"]) for it in items]
    suggested_v = ", ".join(ids)

    return {
        "work_date": work_date.isoformat(),
        "has_day": True,
        "day_id": day_id,
        "start_time": day.get("start_time"),
        "end_time": day.get("end_time"),
        "lunch_out": day.get("lunch_out"),
        "lunch_in": day.get("lunch_in"),
        "punch_hours": ph,
        "punch_hm": _hm_from_hours(ph),
        "completed_work_sum": round(cw_sum, 4),
        "completed_work_hm": _hm_from_hours(cw_sum),
        "completed_work_estimativa_sum": round(cw_est, 4),
        "completed_work_estimativa_hm": _hm_from_hours(cw_est),
        "gap_hours": gap,
        "gap_hm": _hm_from_hours(gap) if gap is not None else "—",
        "items": [
            {
                "wi_id": it["wi_id"],
                "title": it["title"],
                "work_item_type": it["work_item_type"],
                "completed_work": it["completed_work"],
                "original_estimate": it["original_estimate"],
                "is_estimativa": bool(it["is_estimativa"]),
                "closed_at": it["closed_at"],
            }
            for it in items
        ],
        "suggested_v": suggested_v,
        "status": day["status"],
        "sharepoint_note": (
            "Na planilha: coluna P recebe as horas do PONTO; coluna V recebe os IDs. "
            "A nota fiscal divide P igualmente entre os IDs em V — não usa a soma do Completed Work."
        ),
    }


def example_fictitious_summary() -> dict[str, Any]:
    return {
        "work_date": "2026-12-13",
        "start_time": "08:30",
        "end_time": "19:15",
        "punch_hm": "9:45",
        "completed_work_hm": "6:00",
        "completed_work_estimativa_hm": "1:00",
        "gap_hm": "2:45",
        "items": [
            {
                "wi_id": 27282,
                "title": "Medicamentos - Ajustar dashboard",
                "work_item_type": "Task",
                "completed_work": 6.0,
                "is_estimativa": False,
            },
            {
                "wi_id": 27001,
                "title": "Estimativa US 26359 - integração GEAP",
                "work_item_type": "Task",
                "completed_work": 1.0,
                "is_estimativa": True,
            },
        ],
        "suggested_v": "27282, 27001",
        "sharepoint_note": "P = 9:45 (ponto); V = 27282, 27001",
    }