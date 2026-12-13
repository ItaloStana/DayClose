from __future__ import annotations

import secrets
from typing import Any

from fastapi import HTTPException, Request

from app.config import AUTH_ENABLED, AUTH_PASSWORD, AUTH_USERNAME
from app.tokens import verify_access_token

SESSION_USER_KEY = "dayclose_user"


def credentials_configured() -> bool:
    return AUTH_ENABLED


def verify_login(username: str, password: str) -> bool:
    if not AUTH_ENABLED:
        return True
    user_ok = secrets.compare_digest(username.strip(), AUTH_USERNAME)
    pass_ok = secrets.compare_digest(password, AUTH_PASSWORD)
    return user_ok and pass_ok


def login_session(request: Request, username: str) -> None:
    request.session[SESSION_USER_KEY] = username


def logout_session(request: Request) -> None:
    request.session.pop(SESSION_USER_KEY, None)


def session_user(request: Request) -> str | None:
    if not AUTH_ENABLED:
        return AUTH_USERNAME or "local"
    return request.session.get(SESSION_USER_KEY)


def bearer_user(request: Request) -> str | None:
    header = request.headers.get("Authorization", "")
    if not header.lower().startswith("bearer "):
        return None
    token = header[7:].strip()
    if not token:
        return None
    return verify_access_token(token)


def resolve_user(request: Request) -> str | None:
    if not AUTH_ENABLED:
        return AUTH_USERNAME or "local"
    user = bearer_user(request)
    if user:
        return user
    return session_user(request)


def require_user(request: Request) -> str:
    user = resolve_user(request)
    if not user:
        raise HTTPException(status_code=401, detail="Não autenticado")
    return str(user)


PUBLIC_PREFIXES = (
    "/api/health",
    "/api/login",
    "/api/logout",
    "/login",
    "/static",
)


def is_public_path(path: str) -> bool:
    return any(path == p or path.startswith(p + "/") for p in PUBLIC_PREFIXES)