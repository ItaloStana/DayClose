from __future__ import annotations

import os
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent

_data = os.environ.get("DAYCLOSE_DATA_DIR")
DATA_DIR = Path(_data) if _data else ROOT / "data"
DB_PATH = DATA_DIR / "ponto.db"
TOKEN_CACHE = DATA_DIR / "msal_token_cache.bin"

AUTH_USERNAME = os.environ.get("DAYCLOSE_AUTH_USER", "italo")
AUTH_PASSWORD = os.environ.get("DAYCLOSE_AUTH_PASSWORD", "")
AUTH_ENABLED = bool(AUTH_PASSWORD)

SESSION_SECRET = os.environ.get("DAYCLOSE_SESSION_SECRET", "")
if AUTH_ENABLED and not SESSION_SECRET:
    raise RuntimeError(
        "Defina DAYCLOSE_SESSION_SECRET quando DAYCLOSE_AUTH_PASSWORD estiver configurado."
    )
if not SESSION_SECRET:
    SESSION_SECRET = "dev-only-change-in-production"

SHAREPOINT_SHARE_URL = (
    "https://zdzcodecombr-my.sharepoint.com/:x:/g/personal/"
    "zdzislaw_zdzcode_com_br/IQBeTeBCYWhTQ5NR4PUOJyX1AXSocq3NoYyFKt2iijYo_VM"
)
SHAREPOINT_DOWNLOAD_URL = (
    "https://zdzcodecombr-my.sharepoint.com/:x:/g/personal/"
    "zdzislaw_zdzcode_com_br/IQBeTeBCYWhTQ5NR4PUOJyX1AXSocq3NoYyFKt2iijYo_VM?download=1"
)

ADO_ORG = "inpart"
ADO_PROJECT_ID = "f98db549-556c-46f6-be5e-f36cd4954153"
ADO_PROJECT_NAME = "Inpart Saúde Projetos"
ADO_USER_DISPLAY = "Italo Maranhão"
ADO_POLL_SECONDS = int(os.environ.get("PONTO_ADO_POLL_SECONDS", "300"))

LUNCH_OUT = "12:00"
LUNCH_IN = "13:00"
DEFAULT_PROJECT_COL = "Implantação"

# Microsoft public client (device code) — login só no seu tenant/conta
MSAL_CLIENT_ID = os.environ.get(
    "PONTO_MSAL_CLIENT_ID", "14d82eec-204b-4c3f-b4775babdac8a"
)
MSAL_SCOPES = ["Files.ReadWrite.All", "offline_access"]

PORT = int(os.environ.get("PORT", os.environ.get("DAYCLOSE_PORT", "8765")))
HOST = os.environ.get("HOST", "0.0.0.0" if os.environ.get("PORT") else "127.0.0.1")

API_ONLY = os.environ.get("DAYCLOSE_API_ONLY", "1" if os.environ.get("PORT") else "0") == "1"

_cors = os.environ.get("DAYCLOSE_CORS_ORIGINS", "")
CORS_ORIGINS = [o.strip() for o in _cors.split(",") if o.strip()]