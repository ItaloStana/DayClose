from __future__ import annotations

import asyncio
import logging
from contextlib import asynccontextmanager
from datetime import date, datetime
from zoneinfo import ZoneInfo

from fastapi import FastAPI, HTTPException, Request
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import FileResponse, JSONResponse, RedirectResponse
from fastapi.staticfiles import StaticFiles
from pydantic import BaseModel, Field
from starlette.middleware.sessions import SessionMiddleware

from app import db
from app.ado_poll import poll_closed_work_items
from app.auth import (
    credentials_configured,
    is_public_path,
    login_session,
    logout_session,
    require_user,
    resolve_user,
    verify_login,
)
from app.config import (
    ADO_POLL_SECONDS,
    API_ONLY,
    AUTH_ENABLED,
    CORS_ORIGINS,
    HOST,
    PORT,
    ROOT,
    SESSION_SECRET,
)
from app.tokens import create_access_token
from app.excel_sync import (
    MicrosoftDeviceCodeRequired,
    complete_microsoft_device_flow,
    sync_day_to_sharepoint,
)
from app.summary import build_daily_summary, example_fictitious_summary

logging.basicConfig(level=logging.INFO)
log = logging.getLogger("dayclose")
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
app.add_middleware(SessionMiddleware, secret_key=SESSION_SECRET, https_only=bool(__import__("os").environ.get("PORT")))
_cors_list = list(CORS_ORIGINS)
if not any(o.endswith(".vercel.app") for o in _cors_list):
    _cors_list.append("https://day-close.vercel.app")
app.add_middleware(
    CORSMiddleware,
    allow_origin_regex=r"https://.*\.vercel\.app",
    allow_origins=_cors_list,
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)
log.info("CORS origins: %s (+ *.vercel.app)", _cors_list)

static_dir = ROOT / "static"


class DayTimesBody(BaseModel):
    start_time: str | None = Field(None, examples=["08:30"])
    end_time: str | None = Field(None, examples=["19:00"])
    lunch_out: str | None = None
    lunch_in: str | None = None


class SharepointBody(BaseModel):
    extra_ids: list[int] = Field(default_factory=list)


class LoginBody(BaseModel):
    username: str
    password: str


class MicrosoftCompleteBody(BaseModel):
    flow_id: str


@app.middleware("http")
async def auth_gate(request: Request, call_next):
    if not AUTH_ENABLED:
        return await call_next(request)
    path = request.url.path
    if is_public_path(path):
        return await call_next(request)
    if resolve_user(request):
        return await call_next(request)
    if path.startswith("/api/"):
        return JSONResponse({"detail": "Não autenticado"}, status_code=401)
    return RedirectResponse(url="/login")


def _summary_should_highlight() -> bool:
    now = datetime.now(TZ)
    return now.hour >= 19 and now.minute >= 30


@app.post("/api/login")
def api_login(body: LoginBody, request: Request):
    if not verify_login(body.username, body.password):
        raise HTTPException(status_code=401, detail="Credenciais inválidas")
    user = body.username.strip()
    login_session(request, user)
    return {
        "ok": True,
        "user": user,
        "token": create_access_token(user),
    }


@app.post("/api/logout")
def api_logout(request: Request):
    logout_session(request)
    return {"ok": True}


@app.get("/api/me")
def api_me(request: Request):
    user = resolve_user(request)
    return {"user": user, "auth_enabled": AUTH_ENABLED}


@app.get("/api/health")
def health():
    return {
        "ok": True,
        "auth": AUTH_ENABLED,
        "ado_poll_seconds": ADO_POLL_SECONDS,
        "last_ado_poll": db.get_setting("ado_poll_last_run"),
    }


@app.get("/api/today")
def today(request: Request):
    require_user(request)
    d = datetime.now(TZ).date()
    db.ensure_day(d)
    summary = build_daily_summary(d)
    summary["show_summary_banner"] = _summary_should_highlight()
    return summary


@app.get("/api/day/{iso_date}")
def day_by_date(iso_date: str, request: Request):
    require_user(request)
    try:
        d = date.fromisoformat(iso_date)
    except ValueError:
        raise HTTPException(400, "Data inválida (use YYYY-MM-DD)")
    db.ensure_day(d)
    summary = build_daily_summary(d)
    summary["show_summary_banner"] = _summary_should_highlight()
    return summary


@app.put("/api/day/{iso_date}/times")
def set_times(iso_date: str, body: DayTimesBody, request: Request):
    require_user(request)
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
def ado_poll_now(request: Request):
    require_user(request)
    try:
        return poll_closed_work_items()
    except Exception as e:
        raise HTTPException(500, str(e))


@app.post("/api/microsoft/complete")
def microsoft_complete(body: MicrosoftCompleteBody, request: Request):
    require_user(request)
    try:
        complete_microsoft_device_flow(body.flow_id)
        return {"ok": True}
    except Exception as e:
        raise HTTPException(500, str(e))


@app.post("/api/day/{iso_date}/sharepoint")
def send_sharepoint(iso_date: str, body: SharepointBody, request: Request):
    require_user(request)
    day = db.get_day_by_date(date.fromisoformat(iso_date))
    if not day:
        raise HTTPException(404, "Dia não encontrado")
    try:
        result = sync_day_to_sharepoint(int(day["id"]), body.extra_ids)
        return result
    except MicrosoftDeviceCodeRequired as dc:
        return JSONResponse(
            {
                "needs_microsoft_login": True,
                "flow_id": dc.flow_id,
                "user_code": dc.user_code,
                "verification_uri": dc.verification_uri,
                "message": dc.message,
            },
            status_code=428,
        )
    except Exception as e:
        log.exception("SharePoint")
        raise HTTPException(500, str(e))


@app.get("/api/example-summary")
def example_summary(request: Request):
    require_user(request)
    return example_fictitious_summary()


if not API_ONLY:

    @app.get("/login")
    def login_page():
        return FileResponse(static_dir / "login.html")

    @app.get("/app")
    def app_page(request: Request):
        if AUTH_ENABLED and not resolve_user(request):
            return RedirectResponse("/login")
        return FileResponse(static_dir / "index.html")

    @app.get("/")
    def root(request: Request):
        if AUTH_ENABLED and not resolve_user(request):
            return RedirectResponse("/login")
        return RedirectResponse("/app")

    app.mount("/static", StaticFiles(directory=static_dir), name="static")
else:

    @app.get("/")
    def api_root():
        return {
            "service": "DayClose API",
            "docs": "/docs",
            "health": "/api/health",
        }

    log.info("Modo API_ONLY — frontend na Vercel")


def run():
    import uvicorn

    if credentials_configured():
        log.info("Autenticação ativa (DAYCLOSE_AUTH_*)")
    uvicorn.run("app.main:app", host=HOST, port=PORT, reload=False)


if __name__ == "__main__":
    run()