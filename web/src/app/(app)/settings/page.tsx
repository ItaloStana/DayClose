"use client";

import { daycloseApi, type HourlyRateEntry, type WorkbookSidebar } from "@/lib/api";
import { useEffect, useState } from "react";
import { CloudDownload, Trash2 } from "lucide-react";

type Tab = "geral" | "hora" | "sharepoint";

function defaultYm() {
  const n = new Date();
  return `${n.getFullYear()}-${String(n.getMonth() + 1).padStart(2, "0")}`;
}

export default function SettingsPage() {
  const [tab, setTab] = useState<Tab>("geral");
  const [rateHistory, setRateHistory] = useState<HourlyRateEntry[]>([]);
  const [newRate, setNewRate] = useState(22);
  const [refMonth, setRefMonth] = useState(defaultYm);
  const [applyThisMonth, setApplyThisMonth] = useState(false);
  const [expenses, setExpenses] = useState(150);
  const [nfPct, setNfPct] = useState(0);
  const [presets, setPresets] = useState<string[]>(["Implantação"]);
  const [newPreset, setNewPreset] = useState("");
  const [workbooks, setWorkbooks] = useState<WorkbookSidebar[]>([]);
  const [wbTitle, setWbTitle] = useState("");
  const [wbUrl, setWbUrl] = useState("");
  const [importingId, setImportingId] = useState<number | null>(null);
  const [msg, setMsg] = useState<string | null>(null);

  function flash(text: string) {
    setMsg(text);
    setTimeout(() => setMsg(null), 5000);
  }

  useEffect(() => {
    daycloseApi.settings().then((s) => {
      setNewRate(s.hourlyRateNormal);
      setRateHistory(s.hourlyRateHistory?.length ? [...s.hourlyRateHistory] : [{ effectiveFrom: "2000-01", rate: s.hourlyRateNormal }]);
      setExpenses(s.fixedExpenses);
      setNfPct(s.nfTaxPercent ?? 0);
      setPresets(s.projectPresets?.length ? s.projectPresets : [s.defaultProject]);
    });
    daycloseApi.workbooks().then(setWorkbooks).catch(() => {});
  }, []);

  function addPreset() {
    const name = newPreset.trim();
    if (!name || presets.includes(name)) return;
    setPresets([...presets, name]);
    setNewPreset("");
  }

  function removePreset(name: string) {
    setPresets(presets.filter((p) => p !== name));
  }

  async function save() {
    await daycloseApi.updateSettings({
      fixedExpenses: expenses,
      nfTaxPercent: nfPct,
      projectPresets: presets,
    });
    flash("Salvo.");
  }

  async function reloadRates() {
    const s = await daycloseApi.settings();
    setNewRate(s.hourlyRateNormal);
    setRateHistory(s.hourlyRateHistory ?? []);
  }

  async function saveRateHistory() {
    await daycloseApi.updateSettings({ hourlyRateHistory: rateHistory });
    await reloadRates();
    flash("Histórico de hora salvo. Projeções antigas recalculadas.");
  }

  async function addRateAdjustment() {
    await daycloseApi.updateSettings({
      newHourlyRate: { rate: newRate, referenceMonth: refMonth, applyThisMonth },
    });
    await reloadRates();
    flash(
      applyThisMonth
        ? `Reajuste R$ ${newRate} valendo desde ${refMonth}.`
        : `Reajuste R$ ${newRate} a partir do mês seguinte a ${refMonth}.`,
    );
  }

  function updateHistoryRow(index: number, patch: Partial<HourlyRateEntry>) {
    setRateHistory((rows) => rows.map((r, i) => (i === index ? { ...r, ...patch } : r)));
  }

  function removeHistoryRow(index: number) {
    setRateHistory((rows) => rows.filter((_, i) => i !== index));
  }

  async function poll() {
    const r = await daycloseApi.pollAdo();
    flash(`ADO: +${r.added} itens (${r.candidates} candidatos).`);
  }

  async function addWorkbook() {
    const r = await daycloseApi.createWorkbook(wbTitle, wbUrl);
    setWbTitle("");
    setWbUrl("");
    const list = await daycloseApi.workbooks();
    setWorkbooks(list);
    flash(`Planilha “${r.title}” salva com ${r.sheetMonths.length} abas detectadas.`);
  }

  async function importWorkbook(id: number, title: string) {
    setImportingId(id);
    try {
      const r = await daycloseApi.importWorkbook(id);
      const list = await daycloseApi.workbooks();
      setWorkbooks(list);
      flash(`${title}: ${r.importedDays} dias importados. Atualize a página principal (F5) no menu.`);
    } catch (e) {
      alert(e instanceof Error ? e.message : "Falha ao importar");
    } finally {
      setImportingId(null);
    }
  }

  async function refreshSheets(id: number) {
    const r = await daycloseApi.refreshWorkbookSheets(id);
    const list = await daycloseApi.workbooks();
    setWorkbooks(list);
    flash(`${r.sheetMonths.length} meses detectados na planilha.`);
  }

  async function removeWorkbook(id: number, title: string) {
    if (!confirm(`Remover “${title}” e todos os dias salvos dessa planilha?`)) return;
    await daycloseApi.deleteWorkbook(id);
    setWorkbooks(await daycloseApi.workbooks());
  }

  return (
    <div className="max-w-2xl space-y-6">
      <h1 className="text-3xl font-black text-[#1E1B4B]">Configurações</h1>

      <div className="flex gap-2 border-b border-violet-100 pb-2">
        <button
          type="button"
          onClick={() => setTab("geral")}
          className={`px-4 py-2 rounded-xl text-sm font-bold ${
            tab === "geral" ? "bg-[#F3E8FF] text-[#7C3AED]" : "text-gray-500"
          }`}
        >
          NF &amp; projetos
        </button>
        <button
          type="button"
          onClick={() => setTab("hora")}
          className={`px-4 py-2 rounded-xl text-sm font-bold ${
            tab === "hora" ? "bg-[#F3E8FF] text-[#7C3AED]" : "text-gray-500"
          }`}
        >
          Valor da hora
        </button>
        <button
          type="button"
          onClick={() => setTab("sharepoint")}
          className={`px-4 py-2 rounded-xl text-sm font-bold ${
            tab === "sharepoint" ? "bg-[#F3E8FF] text-[#7C3AED]" : "text-gray-500"
          }`}
        >
          Planilhas SharePoint
        </button>
      </div>

      {tab === "geral" && (
        <div className="rounded-3xl border border-violet-100 bg-white p-6 shadow-sm space-y-4">
          <label className="block text-sm font-semibold text-gray-500">
            Percentual pago na NF (%)
            <input
              type="number"
              step="0.01"
              min={0}
              max={100}
              className="mt-1 w-full rounded-xl border border-gray-200 px-3 py-2 font-bold"
              value={nfPct}
              onChange={(e) => setNfPct(Number(e.target.value))}
            />
          </label>
          <h2 className="text-sm font-bold text-[#7C3AED] uppercase tracking-wide pt-2">Projetos (SharePoint col. U)</h2>
          <div className="flex flex-wrap gap-2">
            {presets.map((p) => (
              <span
                key={p}
                className="inline-flex items-center gap-2 rounded-xl bg-[#F3E8FF] text-[#5B21B6] px-3 py-1 text-sm font-bold"
              >
                {p}
                <button type="button" className="text-[#7C3AED] hover:text-red-600" onClick={() => removePreset(p)}>
                  ×
                </button>
              </span>
            ))}
          </div>
          <div className="flex gap-2">
            <input
              className="flex-1 rounded-xl border border-gray-200 px-3 py-2 font-semibold"
              placeholder="Novo projeto"
              value={newPreset}
              onChange={(e) => setNewPreset(e.target.value)}
              onKeyDown={(e) => e.key === "Enter" && (e.preventDefault(), addPreset())}
            />
            <button
              type="button"
              onClick={addPreset}
              className="rounded-xl border border-violet-200 px-4 font-bold text-[#7C3AED] hover:bg-[#F3E8FF]"
            >
              Adicionar
            </button>
          </div>
          <label className="block text-sm font-semibold text-gray-500">
            Ajuda de custo na NF (R$)
            <input
              type="number"
              step="0.01"
              className="mt-1 w-full rounded-xl border border-gray-200 px-3 py-2 font-bold"
              value={expenses}
              onChange={(e) => setExpenses(Number(e.target.value))}
            />
          </label>
          <button
            type="button"
            onClick={save}
            className="w-full rounded-2xl bg-[#7C3AED] text-white font-black py-3 hover:bg-[#6D28D9]"
          >
            Salvar
          </button>
          <button
            type="button"
            onClick={poll}
            className="w-full rounded-2xl border border-violet-200 text-[#7C3AED] font-bold py-3 hover:bg-[#F3E8FF]"
          >
            Poll ADO agora
          </button>
        </div>
      )}

      {tab === "hora" && (
        <div className="space-y-6">
          <div className="rounded-3xl border border-violet-100 bg-white p-6 shadow-sm space-y-4">
            <h2 className="font-black text-[#1E1B4B]">Novo reajuste</h2>
            <p className="text-xs text-gray-500">
              Por padrão o valor vale a partir do <strong>próximo</strong> mês (como na sua empresa). Marque a opção abaixo se o reajuste já vale no mês de referência.
            </p>
            <div className="grid sm:grid-cols-2 gap-4">
              <label className="block text-sm font-semibold text-gray-500">
                Valor hora (R$)
                <input
                  type="number"
                  step="0.01"
                  className="mt-1 w-full rounded-xl border border-gray-200 px-3 py-2 font-bold"
                  value={newRate}
                  onChange={(e) => setNewRate(Number(e.target.value))}
                />
              </label>
              <label className="block text-sm font-semibold text-gray-500">
                Mês de referência
                <input
                  type="month"
                  className="mt-1 w-full rounded-xl border border-gray-200 px-3 py-2 font-bold"
                  value={refMonth}
                  onChange={(e) => setRefMonth(e.target.value)}
                />
              </label>
            </div>
            <label className="flex items-center gap-2 text-sm font-semibold text-gray-700">
              <input
                type="checkbox"
                checked={applyThisMonth}
                onChange={(e) => setApplyThisMonth(e.target.checked)}
                className="rounded border-gray-300"
              />
              Reajuste já conta a partir deste mês
            </label>
            <button
              type="button"
              onClick={addRateAdjustment}
              className="w-full rounded-2xl bg-[#7C3AED] text-white font-black py-3 hover:bg-[#6D28D9]"
            >
              Registrar reajuste
            </button>
          </div>

          <div className="rounded-3xl border border-violet-100 bg-white p-6 shadow-sm space-y-4">
            <h2 className="font-black text-[#1E1B4B]">Histórico (meses passados)</h2>
            <p className="text-xs text-gray-500">
              Edite o mês <code className="bg-gray-100 px-1 rounded">yyyy-MM</code> em que cada valor passou a valer. Use para corrigir meses antigos após reajuste semestral.
            </p>
            <ul className="space-y-3">
              {rateHistory.map((row, index) => (
                <li key={`${row.effectiveFrom}-${index}`} className="flex flex-wrap gap-2 items-center">
                  <span className="text-xs font-bold text-gray-400 w-14">desde</span>
                  <input
                    type="month"
                    className="rounded-xl border border-gray-200 px-2 py-1.5 text-sm font-bold"
                    value={row.effectiveFrom}
                    onChange={(e) => updateHistoryRow(index, { effectiveFrom: e.target.value })}
                  />
                  <input
                    type="number"
                    step="0.01"
                    className="rounded-xl border border-gray-200 px-2 py-1.5 text-sm font-bold w-28"
                    value={row.rate}
                    onChange={(e) => updateHistoryRow(index, { rate: Number(e.target.value) })}
                  />
                  <span className="text-xs text-gray-500">R$/h</span>
                  {rateHistory.length > 1 && (
                    <button type="button" className="text-red-500 text-xs font-bold" onClick={() => removeHistoryRow(index)}>
                      remover
                    </button>
                  )}
                </li>
              ))}
            </ul>
            <button
              type="button"
              onClick={() => setRateHistory([...rateHistory, { effectiveFrom: defaultYm(), rate: newRate }])}
              className="text-sm font-bold text-[#7C3AED]"
            >
              + Adicionar linha
            </button>
            <button
              type="button"
              onClick={saveRateHistory}
              className="w-full rounded-2xl border-2 border-[#7C3AED] text-[#7C3AED] font-black py-3 hover:bg-[#F3E8FF]"
            >
              Salvar histórico
            </button>
          </div>
        </div>
      )}

      {tab === "sharepoint" && (
        <div className="space-y-6">
          <div className="rounded-3xl border border-violet-100 bg-white p-6 shadow-sm space-y-4">
            <h2 className="font-black text-[#1E1B4B]">Nova planilha</h2>
            <p className="text-xs text-gray-500">
              Cole o link de compartilhamento do Excel no OneDrive/SharePoint (o mesmo que você usa no navegador).
            </p>
            <input
              className="w-full rounded-xl border border-gray-200 px-3 py-2 font-bold"
              placeholder="Nome (ex. Italo 2026)"
              value={wbTitle}
              onChange={(e) => setWbTitle(e.target.value)}
            />
            <input
              className="w-full rounded-xl border border-gray-200 px-3 py-2 text-sm"
              placeholder="https://…sharepoint.com/...?..."
              value={wbUrl}
              onChange={(e) => setWbUrl(e.target.value)}
            />
            <button
              type="button"
              onClick={addWorkbook}
              disabled={!wbTitle.trim() || !wbUrl.trim()}
              className="w-full rounded-2xl bg-[#7C3AED] text-white font-black py-3 hover:bg-[#6D28D9] disabled:opacity-50"
            >
              Salvar e detectar meses
            </button>
          </div>

          <ul className="space-y-3">
            {workbooks.map((wb) => (
              <li
                key={wb.id}
                className="rounded-2xl border border-violet-100 bg-white p-4 flex flex-col sm:flex-row sm:items-center gap-3"
              >
                <div className="flex-1 min-w-0">
                  <p className="font-black text-[#1E1B4B] truncate">{wb.title}</p>
                  <p className="text-xs text-gray-400">{wb.months.length} meses no menu</p>
                </div>
                <div className="flex flex-wrap gap-2">
                  <button
                    type="button"
                    onClick={() => refreshSheets(wb.id)}
                    className="rounded-xl border border-gray-200 px-3 py-2 text-xs font-bold text-gray-600"
                  >
                    Atualizar abas
                  </button>
                  <button
                    type="button"
                    onClick={() => importWorkbook(wb.id, wb.title)}
                    disabled={importingId === wb.id}
                    className="inline-flex items-center gap-1 rounded-xl border border-violet-200 px-3 py-2 text-xs font-bold text-[#7C3AED] hover:bg-[#F3E8FF] disabled:opacity-50"
                  >
                    <CloudDownload size={14} />
                    {importingId === wb.id ? "Importando…" : "Importar"}
                  </button>
                  {wb.id !== 1 && (
                    <button
                      type="button"
                      onClick={() => removeWorkbook(wb.id, wb.title)}
                      className="rounded-xl border border-red-100 px-3 py-2 text-red-600"
                      aria-label="Remover"
                    >
                      <Trash2 size={14} />
                    </button>
                  )}
                </div>
              </li>
            ))}
          </ul>
        </div>
      )}

      {msg && <p className="text-sm text-emerald-700 font-medium">{msg}</p>}
    </div>
  );
}