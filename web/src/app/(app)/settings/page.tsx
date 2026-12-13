"use client";

import { daycloseApi, type HourlyRateEntry, type WorkbookSidebar } from "@/lib/api";
import { useEffect, useState } from "react";
import { CloudDownload, Trash2 } from "lucide-react";

type Tab = "geral" | "sharepoint";

function defaultYm() {
  const n = new Date();
  return `${n.getFullYear()}-${String(n.getMonth() + 1).padStart(2, "0")}`;
}

function rateForYearMonth(history: HourlyRateEntry[], yearMonth: string, fallback: number): number {
  let hit: HourlyRateEntry | undefined;
  for (const e of history) {
    if (e.effectiveFrom <= yearMonth && (!hit || e.effectiveFrom > hit.effectiveFrom)) hit = e;
  }
  return hit?.rate ?? fallback;
}

export default function SettingsPage() {
  const [tab, setTab] = useState<Tab>("geral");
  const [expandedWb, setExpandedWb] = useState<number | null>(null);
  const [wbRates, setWbRates] = useState<HourlyRateEntry[]>([]);
  const [wbRateNormal, setWbRateNormal] = useState(22);
  const [wbSheetMonths, setWbSheetMonths] = useState<string[]>([]);
  const [selectedMonth, setSelectedMonth] = useState<string | null>(null);
  const [newRate, setNewRate] = useState(22);
  const [refMonth, setRefMonth] = useState(defaultYm);
  const [applyThisMonth, setApplyThisMonth] = useState(true);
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

  async function toggleWorkbookPanel(wbId: number) {
    if (expandedWb === wbId) {
      setExpandedWb(null);
      return;
    }
    const r = await daycloseApi.workbookHourlyRates(wbId);
    setExpandedWb(wbId);
    setWbRates([...r.hourlyRateHistory]);
    setWbRateNormal(r.hourlyRateNormal);
    setWbSheetMonths(r.sheetMonths);
    setSelectedMonth(null);
    setNewRate(r.hourlyRateNormal);
    setRefMonth(defaultYm());
    setApplyThisMonth(true);
  }

  function pickMonth(ym: string) {
    setSelectedMonth(ym);
    setRefMonth(ym);
    setNewRate(rateForYearMonth(wbRates, ym, wbRateNormal));
    setApplyThisMonth(true);
  }

  async function saveWbRateHistory(wbId: number) {
    await daycloseApi.updateWorkbookHourlyRates(wbId, { hourlyRateHistory: wbRates });
    flash("Valor da hora salvo para esta planilha.");
  }

  async function addWbRateAdjustment(wbId: number) {
    await daycloseApi.updateWorkbookHourlyRates(wbId, {
      newHourlyRate: { rate: newRate, referenceMonth: refMonth, applyThisMonth },
    });
    const r = await daycloseApi.workbookHourlyRates(wbId);
    setWbRates(r.hourlyRateHistory);
    setWbRateNormal(r.hourlyRateNormal);
    setNewRate(rateForYearMonth(r.hourlyRateHistory, refMonth, r.hourlyRateNormal));
    flash(applyThisMonth ? `R$/h salvo a partir de ${refMonth}.` : `R$/h vale a partir do mês após ${refMonth}.`);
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
            {workbooks.map((wb) => {
              const open = expandedWb === wb.id;
              const months = open && wbSheetMonths.length ? wbSheetMonths : wb.months.map((m) => m.yearMonth);
              return (
                <li key={wb.id} className="rounded-2xl border border-violet-100 bg-white overflow-hidden">
                  <div className="p-4 flex flex-col sm:flex-row sm:items-center gap-3">
                    <button
                      type="button"
                      className="flex-1 min-w-0 text-left"
                      onClick={() => toggleWorkbookPanel(wb.id)}
                    >
                      <p className="font-black text-[#1E1B4B] truncate">{wb.title}</p>
                      <p className="text-xs text-gray-400">
                        {wb.months.length} meses no menu · clique para {open ? "fechar" : "meses e valor da hora"}
                      </p>
                    </button>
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
                  </div>
                  {open && (
                    <div className="border-t border-violet-50 px-4 pb-4 pt-3 space-y-4 bg-[#FAFAFF]">
                      <div>
                        <p className="text-xs font-bold uppercase text-gray-400 mb-2">Meses da planilha</p>
                        <p className="text-[11px] text-gray-500 mb-2">Clique no mês para ver ou alterar o R$/h daquele período.</p>
                        <div className="flex flex-wrap gap-1.5">
                          {months.map((ym) => {
                            const rate = rateForYearMonth(wbRates, ym, wbRateNormal);
                            const active = selectedMonth === ym;
                            return (
                              <button
                                key={ym}
                                type="button"
                                onClick={() => pickMonth(ym)}
                                className={`text-xs font-bold rounded-lg border px-2.5 py-1.5 text-left transition-colors ${
                                  active
                                    ? "border-[#7C3AED] bg-[#EDE9FE] text-[#5B21B6] ring-2 ring-[#C4B5FD]"
                                    : "bg-white border-violet-100 text-[#5B21B6] hover:bg-[#F5F3FF]"
                                }`}
                              >
                                <span className="block">{ym}</span>
                                <span className={`block text-[10px] font-semibold ${active ? "text-[#7C3AED]" : "text-gray-400"}`}>
                                  {rate} R$/h
                                </span>
                              </button>
                            );
                          })}
                        </div>
                      </div>
                      {selectedMonth ? (
                        <div className="rounded-2xl border-2 border-[#7C3AED] bg-white p-4 space-y-3 shadow-sm">
                          <main>
                            <p className="text-sm font-black text-[#1E1B4B]">Mês {selectedMonth}</p>
                            <p className="text-[11px] text-gray-500 mt-0.5">
                              Vale neste mês e nos seguintes, até outro reajuste com data diferente.
                            </p>
                          </main>
                          <label className="text-xs font-semibold text-gray-500 block">
                            Valor da hora (R$/h)
                            <input
                              type="number"
                              step="0.01"
                              autoFocus
                              className="mt-1 w-full rounded-xl border border-gray-200 px-2 py-2.5 font-bold text-lg"
                              value={newRate}
                              onChange={(e) => setNewRate(Number(e.target.value))}
                            />
                          </label>
                          <label className="flex items-center gap-2 text-xs font-semibold text-gray-700">
                            <input
                              type="checkbox"
                              checked={applyThisMonth}
                              onChange={(e) => setApplyThisMonth(e.target.checked)}
                            />
                            Conta a partir de {selectedMonth} (desmarque para valer só do mês seguinte)
                          </label>
                          <button
                            type="button"
                            onClick={() => addWbRateAdjustment(wb.id)}
                            className="w-full rounded-xl bg-[#7C3AED] text-white text-sm font-black py-2.5"
                          >
                            Salvar para {selectedMonth}
                          </button>
                        </div>
                      ) : (
                        <p className="text-xs text-gray-400 italic rounded-xl border border-dashed border-violet-100 px-3 py-4 text-center">
                          Selecione um mês acima para ajustar o valor da hora.
                        </p>
                      )}
                      <details className="rounded-2xl border border-violet-100 bg-white overflow-hidden">
                        <summary className="cursor-pointer px-4 py-3 text-xs font-bold text-gray-600 hover:bg-[#FAFAFF]">
                          Histórico completo (correção manual)
                        </summary>
                        <div className="border-t border-violet-50 px-4 pb-4 pt-3 space-y-2">
                          <p className="text-[11px] text-gray-500">Desde qual mês cada R$/h passou a valer.</p>
                          {wbRates.map((row, index) => (
                            <div
                              key={`${row.effectiveFrom}-${index}`}
                              className={`flex flex-wrap gap-2 items-center rounded-lg px-1 py-0.5 ${
                                selectedMonth === row.effectiveFrom ? "bg-[#F3E8FF]" : ""
                              }`}
                            >
                              <span className="text-[10px] font-bold text-gray-400">desde</span>
                              <input
                                type="month"
                                className="rounded-lg border px-2 py-1 text-xs font-bold"
                                value={row.effectiveFrom}
                                onChange={(e) =>
                                  setWbRates((rows) =>
                                    rows.map((r, i) => (i === index ? { ...r, effectiveFrom: e.target.value } : r)),
                                  )
                                }
                              />
                              <input
                                type="number"
                                step="0.01"
                                className="rounded-lg border px-2 py-1 text-xs font-bold w-24"
                                value={row.rate}
                                onChange={(e) =>
                                  setWbRates((rows) =>
                                    rows.map((r, i) => (i === index ? { ...r, rate: Number(e.target.value) } : r)),
                                  )
                                }
                              />
                            </div>
                          ))}
                          <button
                            type="button"
                            onClick={() => saveWbRateHistory(wb.id)}
                            className="w-full rounded-xl border-2 border-[#7C3AED] text-[#7C3AED] text-sm font-black py-2"
                          >
                            Salvar histórico
                          </button>
                        </div>
                      </details>
                    </div>
                  )}
                </li>
              );
            })}
          </ul>
        </div>
      )}

      {msg && <p className="text-sm text-emerald-700 font-medium">{msg}</p>}
    </div>
  );
}