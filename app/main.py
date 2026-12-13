from __future__ import annotations

import asyncio
import logging
from contextlib import asynccontextmanager
from datetime import date, datetime
from zoneinfo import ZoneInfo

from fastapi import FastAPI, HTTPException
from fastapi.responses import FileResponse
from fastapi.staticfiles import StaticFiles
from pydantic import BaseModel, Field

from app import db
from app.ado_poll import poll_closed_work_items
from app.config import ADO_POLL_SECONDS, HOST, PORT, ROOT
from app.excel_sync import sync_day_to_sharepoint
from app.summary import build_daily_summary, example_fictitious_summary

logging.basicConfig(level=logging.INFO)
log = logging.getLogger("ponto")
TZ = ZoneInfo("America/Sao_Paulo")


async def _poll_loop():
    while True:
        try:
            poll_closed_work_items()
        except Exception as e:
            log.exception("ADO poll falhou: %s", e)
        await asyncio.sleep(ADO_POLL_SECONDS)


@asynccontextmanager
async def lifespan(app: FastAPI):
    db.init_db()
    task = asyncio.create_task(_poll_loop())
    try:
        poll_closed_work_items()
    except Exception as e:
        log.warning("Primeiro poll ADO: %s", e)
    yield
    task.cancel()


app = FastAPI(title="DayClose", lifespan=lifespan)
static_dir = ROOT / "static"


class DayTimesBody(BaseModel):
    start_time: str | None = Field(None, examples=["08:30"])
    end_time: str | None = Field(None, examples=["19:00"])
    lunch_out: str | None = None
    lunch_in: str | None = None


class SharepointBody(BaseModel):
    extra_ids: list[int] = Field(default_factory=list)


def _summary_should_highlight() -> bool:
    now = datetime.now(TZ)
    return now.hour >= 19 and now.minute >= 30


@app.get("/api/health")
def health():
    return {
        "ok": True,
        "ado_poll_seconds": ADO_POLL_SECONDS,
        "last_ado_poll": db.get_setting("ado_poll_last_run"),
    }


@app.get("/api/today")
def today():
    d = datetime.now(TZ).date()
    db.ensure_day(d)
    summary = build_daily_summary(d)
    summary["show_summary_banner"] = _summary_should_highlight()
    return summary


@app.get("/api/day/{iso_date}")
def day_by_date(iso_date: str):
    try:
        d = date.fromisoformat(iso_date)
    except ValueError:
        raise HTTPException(400, "Data inválida (use YYYY-MM-DD)")
    db.ensure_day(d)
    summary = build_daily_summary(d)
    summary["show_summary_banner"] = _summary_should_highlight()
    return summary


@app.put("/api/day/{iso_date}/times")
def set_times(iso_date: str, body: DayTimesBody):
    try:
        d = date.fromisoformat(iso_date)
    except ValueError:
        raise HTTPException(400, "Data inválida")
    day_id = db.ensure_day(d)
    db.update_day_times(
        day_id,
        body.start_time,
        body.end_time,
        body.lunch_out,
        body.lunch_in,
    )
    return build_daily_summary(d)


@app.post("/api/ado/poll")
def ado_poll_now():
    try:
        return poll_closed_work_items()
    except Exception as e:
        raise HTTPException(500, str(e))


@app.post("/api/day/{iso_date}/sharepoint")
def send_sharepoint(iso_date: str, body: SharepointBody):
    day = db.get_day_by_date(date.fromisoformat(iso_date))
    if not day:
        raise HTTPException(404, "Dia não encontrado")
    try:
        result = sync_day_to_sharepoint(int(day["id"]), body.extra_ids)
        return result
    except Exception as e:
        log.exception("SharePoint")
        raise HTTPException(500, str(e))


@app.get("/api/example-summary")
def example_summary():
    return example_fictitious_summary()


@app.get("/")
def index():
    return FileResponse(static_dir / "index.html")


app.mount("/static", StaticFiles(directory=static_dir), name="static")


def run():
    import uvicorn

    uvicorn.run("app.main:app", host=HOST, port=PORT, reload=False)


if __name__ == "__main__":
    run()