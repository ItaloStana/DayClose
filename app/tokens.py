from __future__ import annotations

from itsdangerous import BadSignature, SignatureExpired, URLSafeTimedSerializer

from app.config import SESSION_SECRET

_SALT = "dayclose-api-token"
_MAX_AGE = 60 * 60 * 24 * 30  # 30 dias


def _serializer() -> URLSafeTimedSerializer:
    return URLSafeTimedSerializer(SESSION_SECRET, salt=_SALT)


def create_access_token(username: str) -> str:
    return _serializer().dumps({"u": username})


def verify_access_token(token: str) -> str | None:
    try:
        data = _serializer().loads(token, max_age=_MAX_AGE)
        return str(data.get("u") or "")
    except (BadSignature, SignatureExpired):
        return None