from __future__ import annotations

import os
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DATA_DIR = ROOT / "data"
DB_PATH = DATA_DIR / "ponto.db"
TOKEN_CACHE = DATA_DIR / "msal_token_cache.bin"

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

HOST = "127.0.0.1"
PORT = 8765