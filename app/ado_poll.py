from __future__ import annotations

import base64
import logging
import os
from datetime import datetime, timedelta, timezone

import httpx

from app import db
from app.config import (
    ADO_ORG,
    ADO_PROJECT_ID,
    ADO_PROJECT_NAME,
    ADO_USER_DISPLAY,
)
from app.timeutil import closed_at_to_local_date

log = logging.getLogger("ado")


def _auth_header() -> dict[str, str]:
    pat = os.environ.get("AZURE_DEVOPS_PAT_INPART", "")
    if not pat:
        raise RuntimeError("Variável AZURE_DEVOPS_PAT_INPART não definida")
    token = base64.b64encode(f":{pat}".encode()).decode()
    return {"Authorization": f"Basic {token}"}


def _base_url() -> str:
    return f"https://dev.azure.com/{ADO_ORG}/{ADO_PROJECT_ID}"


def _is_estimativa(title: str) -> bool:
    return "estimativa" in title.lower()


def poll_closed_work_items() -> dict[str, int]:
    """Busca Tasks/Bugs fechados por Italo e grava no dia local."""
    since = db.get_setting("ado_poll_since")
    if not since:
        since = (datetime.now(timezone.utc) - timedelta(days=14)).isoformat()
    wiql = f"""
SELECT [System.Id]
FROM WorkItems
WHERE [System.TeamProject] = '{ADO_PROJECT_NAME}'
  AND [System.WorkItemType] IN ('Task', 'Bug')
  AND [System.State] = 'Closed'
  AND [System.ChangedBy] = '{ADO_USER_DISPLAY}'
  AND [Microsoft.VSTS.Common.ClosedDate] >= '{since[:10]}'
ORDER BY [Microsoft.VSTS.Common.ClosedDate] DESC
"""
    headers = _auth_header()
    headers["Content-Type"] = "application/json; charset=utf-8"
    with httpx.Client(timeout=60.0) as client:
        r = client.post(
            f"{_base_url()}/_apis/wit/wiql?api-version=7.1",
            headers=headers,
            json={"query": wiql},
        )
        r.raise_for_status()
        ids = [w["id"] for w in r.json().get("workItems", [])]

        newest_closed: str | None = None
        added = 0
        skipped = 0

        for i in range(0, len(ids), 200):
            chunk = ids[i : i + 200]
            batch = {
                "ids": chunk,
                "fields": [
                    "System.Id",
                    "System.Title",
                    "System.WorkItemType",
                    "System.ChangedBy",
                    "Microsoft.VSTS.Common.ClosedDate",
                    "Microsoft.VSTS.Scheduling.CompletedWork",
                    "Microsoft.VSTS.Scheduling.OriginalEstimate",
                ],
            }
            br = client.post(
                f"{_base_url()}/_apis/wit/workitemsbatch?api-version=7.1",
                headers=headers,
                json=batch,
            )
            br.raise_for_status()
            for wi in br.json()["value"]:
                f = wi.get("fields", {})
                wi_id = int(f["System.Id"])
                changed = (f.get("System.ChangedBy") or {}).get(
                    "displayName", ""
                )
                if changed != ADO_USER_DISPLAY:
                    skipped += 1
                    continue
                closed_at = f.get("Microsoft.VSTS.Common.ClosedDate")
                if not closed_at:
                    skipped += 1
                    continue
                if newest_closed is None or closed_at > newest_closed:
                    newest_closed = closed_at
                work_date = closed_at_to_local_date(closed_at)
                day_id = db.ensure_day(work_date)
                title = f.get("System.Title", "")
                db.upsert_closed_item(
                    day_id=day_id,
                    wi_id=wi_id,
                    title=title,
                    work_item_type=f.get("System.WorkItemType", ""),
                    completed_work=f.get("Microsoft.VSTS.Scheduling.CompletedWork"),
                    original_estimate=f.get(
                        "Microsoft.VSTS.Scheduling.OriginalEstimate"
                    ),
                    closed_at=closed_at,
                    is_estimativa=_is_estimativa(title),
                    changed_by=changed,
                )
                added += 1

    if newest_closed:
        db.set_setting("ado_poll_since", newest_closed)
    db.set_setting("ado_poll_last_run", datetime.now(timezone.utc).isoformat())
    log.info("ADO poll: added=%s skipped=%s", added, skipped)
    return {"added": added, "skipped": skipped, "candidates": len(ids)}