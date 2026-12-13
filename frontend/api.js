const TOKEN_KEY = "dayclose_token";

function apiBase() {
  const b = (window.DAYCLOSE_API || "").replace(/\/$/, "");
  return b;
}

function authHeaders(extra = {}) {
  const headers = { ...extra };
  const token = localStorage.getItem(TOKEN_KEY);
  if (token) headers.Authorization = `Bearer ${token}`;
  return headers;
}

async function apiFetch(path, opts = {}) {
  const base = apiBase();
  const url = base ? `${base}${path}` : path;
  const headers = authHeaders(
    opts.body && !(opts.headers || {})["Content-Type"]
      ? { "Content-Type": "application/json", ...(opts.headers || {}) }
      : opts.headers || {}
  );
  const r = await fetch(url, { ...opts, headers });
  if (r.status === 401) {
    localStorage.removeItem(TOKEN_KEY);
    window.location.href = "/login.html";
    throw new Error("auth");
  }
  return r;
}

function saveToken(token) {
  localStorage.setItem(TOKEN_KEY, token);
}

function clearToken() {
  localStorage.removeItem(TOKEN_KEY);
}