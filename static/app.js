const $ = (id) => document.getElementById(id);

async function apiFetch(url, opts = {}) {
  const r = await fetch(url, { credentials: "same-origin", ...opts });
  if (r.status === 401) {
    window.location.href = "/login";
    throw new Error("auth");
  }
  return r;
}

function todayIso() {
  const d = new Date();
  const y = d.getFullYear();
  const m = String(d.getMonth() + 1).padStart(2, "0");
  const day = String(d.getDate()).padStart(2, "0");
  return `${y}-${m}-${day}`;
}

function toInputTime(hm) {
  if (!hm) return "";
  const [h, m] = hm.split(":");
  return `${String(h).padStart(2, "0")}:${String(m).padStart(2, "0")}`;
}

function fromInputTime(v) {
  if (!v) return null;
  const [h, m] = v.split(":");
  return `${parseInt(h, 10)}:${m}`;
}

async function loadDay(iso) {
  const r = await apiFetch(`/api/day/${iso}`);
  const data = await r.json();
  if (data.start_time) {
    const [sh, sm] = data.start_time.split(":");
    $("startTime").value = `${String(sh).padStart(2, "0")}:${sm.padStart(2, "0")}`;
  }
  if (data.end_time) {
    const [eh, em] = data.end_time.split(":");
    $("endTime").value = `${String(eh).padStart(2, "0")}:${em.padStart(2, "0")}`;
  }

  $("mPunch").textContent = data.punch_hm || "—";
  const cw = data.completed_work_hm || "0:00";
  const cwEst = data.completed_work_estimativa_hm;
  $("mCw").textContent = cwEst && cwEst !== "0:00" ? `${cw} (+ ${cwEst} estimativa)` : cw;
  $("mGap").textContent = data.gap_hm || "—";
  $("shareNote").textContent = data.sharepoint_note || "";
  $("suggestedV").textContent = data.suggested_v || "(nenhum fechado hoje)";

  const ul = $("itemList");
  ul.innerHTML = "";
  for (const it of data.items || []) {
    const li = document.createElement("li");
    if (it.is_estimativa) li.classList.add("estimativa");
    const cw = it.completed_work != null ? `${it.completed_work}h` : "—";
    const est = it.is_estimativa ? " · estimativa" : "";
    li.textContent = `#${it.wi_id} ${it.work_item_type} — CW ${cw}${est} — ${it.title}`;
    ul.appendChild(li);
  }

  $("banner").hidden = !data.show_summary_banner;
}

async function saveTimes() {
  const iso = $("workDate").value;
  const body = {
    start_time: fromInputTime($("startTime").value),
    end_time: fromInputTime($("endTime").value),
  };
  const r = await apiFetch(`/api/day/${iso}/times`, {
    method: "PUT",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
  });
  if (!r.ok) {
    $("saveMsg").textContent = "Erro ao salvar";
    $("saveMsg").className = "msg err";
    return;
  }
  $("saveMsg").textContent = "Horários salvos.";
  $("saveMsg").className = "msg ok";
  await loadDay(iso);
}

function parseExtraIds(text) {
  if (!text.trim()) return [];
  return text
    .split(/[,\s;]+/)
    .map((s) => parseInt(s.trim(), 10))
    .filter((n) => !Number.isNaN(n));
}

async function postSharepoint(iso, extra_ids) {
  return apiFetch(`/api/day/${iso}/sharepoint`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ extra_ids }),
  });
}

async function sendSharepoint() {
  const iso = $("workDate").value;
  if (!confirm(`Confirmar envio do dia ${iso} para SharePoint?\n(P = ponto, V = IDs — não usa soma de CW.)`)) {
    return;
  }
  $("spMsg").textContent = "Enviando…";
  $("spMsg").className = "msg";
  const extra_ids = parseExtraIds($("extraIds").value);
  let r = await postSharepoint(iso, extra_ids);
  let data = await r.json().catch(() => ({}));

  if (r.status === 428 && data.needs_microsoft_login) {
    const open = confirm(
      `${data.message}\n\nCódigo: ${data.user_code}\nAbrir ${data.verification_uri} ?`
    );
    if (open) window.open(data.verification_uri, "_blank");
    $("spMsg").textContent = `Informe o código ${data.user_code} no site Microsoft e clique OK no próximo passo.`;
    if (!confirm("Já autorizou no Microsoft? OK para continuar o envio.")) return;
    await apiFetch("/api/microsoft/complete", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ flow_id: data.flow_id }),
    });
    r = await postSharepoint(iso, extra_ids);
    data = await r.json().catch(() => ({}));
  }

  if (!r.ok) {
    $("spMsg").textContent = data.detail || "Falha no envio";
    $("spMsg").className = "msg err";
    return;
  }
  $("spMsg").textContent = `Enviado: aba ${data.sheet}, linha ${data.row}, P≈${data.punch_hours}h, V=${(data.ids || []).join(", ")}`;
  $("spMsg").className = "msg ok";
  await loadDay(iso);
}

async function pollAdo() {
  $("pollMsg").textContent = "Consultando ADO…";
  const r = await apiFetch("/api/ado/poll", { method: "POST" });
  const data = await r.json();
  $("pollMsg").textContent = r.ok
    ? `+${data.added} novos, ${data.skipped} já conhecidos`
    : "Erro";
  await loadDay($("workDate").value);
}

function init() {
  $("workDate").value = todayIso();
  $("workDate").addEventListener("change", () => loadDay($("workDate").value));
  $("btnSave").addEventListener("click", saveTimes);
  $("btnSharepoint").addEventListener("click", sendSharepoint);
  $("btnPoll").addEventListener("click", pollAdo);
  $("btnLogout").addEventListener("click", async () => {
    await apiFetch("/api/logout", { method: "POST" });
    window.location.href = "/login";
  });
  loadDay($("workDate").value);
  setInterval(() => loadDay($("workDate").value), 5 * 60 * 1000);
}

init();