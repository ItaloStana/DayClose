from __future__ import annotations

import base64
import logging
import tempfile
from datetime import date
from pathlib import Path

import httpx
from openpyxl import load_workbook

from app import db
from app.config import (
    DEFAULT_PROJECT_COL,
    MSAL_CLIENT_ID,
    MSAL_SCOPES,
    SHAREPOINT_DOWNLOAD_URL,
    SHAREPOINT_SHARE_URL,
    TOKEN_CACHE,
)
from app.timeutil import hours_to_excel_fraction, punch_hours, time_to_excel_fraction

log = logging.getLogger("excel")

try:
    import msal
except ImportError:  # pragma: no cover
    msal = None

_pending_device_flows: dict[str, dict] = {}


class MicrosoftDeviceCodeRequired(Exception):
    def __init__(
        self,
        flow_id: str,
        user_code: str,
        verification_uri: str,
        message: str,
    ):
        self.flow_id = flow_id
        self.user_code = user_code
        self.verification_uri = verification_uri
        self.message = message
        super().__init__(message)


def _share_to_drive_item_url() -> str:
    encoded = base64.urlsafe_b64encode(SHAREPOINT_SHARE_URL.encode()).decode().rstrip("=")
    return f"https://graph.microsoft.com/v1.0/shares/u!{encoded}/driveItem"


def _token_cache():
    if msal is None:
        return None
    return msal.SerializableTokenCache()


def _msal_app(cache):
    if msal is None:
        raise RuntimeError("msal não instalado")
    return msal.PublicClientApplication(
        MSAL_CLIENT_ID,
        authority="https://login.microsoftonline.com/common",
        token_cache=cache,
    )


def _persist_cache(cache) -> None:
    if cache.has_state_changed:
        TOKEN_CACHE.parent.mkdir(parents=True, exist_ok=True)
        TOKEN_CACHE.write_text(cache.serialize())


def complete_microsoft_device_flow(flow_id: str) -> None:
    flow = _pending_device_flows.get(flow_id)
    if not flow:
        raise RuntimeError("Fluxo Microsoft expirado. Inicie o envio novamente.")
    cache = _token_cache()
    if TOKEN_CACHE.exists():
        cache.deserialize(TOKEN_CACHE.read_text())
    app = _msal_app(cache)
    result = app.acquire_token_by_device_flow(flow)
    _pending_device_flows.pop(flow_id, None)
    _persist_cache(cache)
    if "access_token" not in result:
        raise RuntimeError(result.get("error_description", "Falha no login Microsoft"))


def get_graph_access_token() -> str:
    cache = _token_cache()
    if TOKEN_CACHE.exists():
        cache.deserialize(TOKEN_CACHE.read_text())
    app = _msal_app(cache)
    accounts = app.get_accounts()
    result = None
    if accounts:
        result = app.acquire_token_silent(MSAL_SCOPES, account=accounts[0])
    if result and "access_token" in result:
        _persist_cache(cache)
        return result["access_token"]

    import os
    import uuid

    if os.environ.get("PORT") or os.environ.get("DAYCLOSE_HEADLESS"):
        flow = app.initiate_device_flow(scopes=MSAL_SCOPES)
        if "user_code" not in flow:
            raise RuntimeError("Não foi possível iniciar login Microsoft (device flow)")
        flow_id = str(uuid.uuid4())
        _pending_device_flows[flow_id] = flow
        raise MicrosoftDeviceCodeRequired(
            flow_id,
            flow["user_code"],
            flow["verification_uri"],
            flow.get("message", "Autorize no navegador"),
        )

    result = app.acquire_token_interactive(scopes=MSAL_SCOPES)
    _persist_cache(cache)
    if "access_token" not in result:
        raise RuntimeError(result.get("error_description", "Falha no login Microsoft"))
    return result["access_token"]


def download_workbook(path: Path) -> None:
    with httpx.Client(timeout=120.0, follow_redirects=True) as client:
        r = client.get(SHAREPOINT_DOWNLOAD_URL)
        r.raise_for_status()
        path.write_bytes(r.content)


def apply_day_to_workbook(
    wb_path: Path,
    work_date: date,
    start: str,
    end: str,
    lunch_out: str,
    lunch_in: str,
    wi_ids: list[int],
    project: str = DEFAULT_PROJECT_COL,
) -> None:
    sheet_name = work_date.strftime("%Y-%m")
    day_num = work_date.day
    row = 6 + day_num

    hours = punch_hours(start, end, lunch_out, lunch_in)
    if hours is None:
        raise ValueError("Horário de início/fim obrigatório para enviar")

    wb = load_workbook(wb_path)
    if sheet_name not in wb.sheetnames:
        raise ValueError(f"Aba {sheet_name} não existe na planilha")
    ws = wb[sheet_name]

    ws[f"E{row}"] = time_to_excel_fraction(start)
    ws[f"F{row}"] = time_to_excel_fraction(lunch_out)
    ws[f"G{row}"] = time_to_excel_fraction(lunch_in)
    ws[f"H{row}"] = time_to_excel_fraction(end)
    ws[f"P{row}"] = hours_to_excel_fraction(hours)
    ws[f"U{row}"] = project
    ws[f"V{row}"] = ", ".join(str(i) for i in wi_ids)

    wb.save(wb_path)


def upload_workbook(path: Path, access_token: str) -> None:
    meta_url = _share_to_drive_item_url()
    headers = {"Authorization": f"Bearer {access_token}"}
    with httpx.Client(timeout=120.0) as client:
        meta = client.get(meta_url, headers=headers)
        meta.raise_for_status()
        item = meta.json()
        upload_url = (
            f"https://graph.microsoft.com/v1.0/drives/{item['parentReference']['driveId']}"
            f"/items/{item['id']}/content"
        )
        content = path.read_bytes()
        up = client.put(
            upload_url,
            headers={**headers, "Content-Type": "application/octet-stream"},
            content=content,
        )
        up.raise_for_status()


def sync_day_to_sharepoint(day_id: int, extra_ids: list[int] | None = None) -> dict:
    day = db.get_day(day_id)
    if not day:
        raise ValueError("Dia não encontrado")
    if not day.get("start_time") or not day.get("end_time"):
        raise ValueError("Informe início e fim do expediente antes de enviar")

    work_date = date.fromisoformat(day["work_date"])
    items = db.list_closed_for_day(day_id)
    ids = [int(it["wi_id"]) for it in items]
    if extra_ids:
        for eid in extra_ids:
            if eid not in ids:
                ids.append(eid)

    hours = punch_hours(
        day["start_time"],
        day["end_time"],
        day.get("lunch_out") or "12:00",
        day.get("lunch_in") or "13:00",
    )

    with tempfile.TemporaryDirectory() as td:
        xlsx = Path(td) / "ITALO_2026.xlsx"
        download_workbook(xlsx)
        apply_day_to_workbook(
            xlsx,
            work_date,
            day["start_time"],
            day["end_time"],
            day.get("lunch_out") or "12:00",
            day.get("lunch_in") or "13:00",
            ids,
        )
        token = get_graph_access_token()
        upload_workbook(xlsx, token)

    db.mark_day_sent(day_id)
    return {
        "ok": True,
        "work_date": day["work_date"],
        "row": 6 + work_date.day,
        "sheet": work_date.strftime("%Y-%m"),
        "punch_hours": hours,
        "ids": ids,
    }