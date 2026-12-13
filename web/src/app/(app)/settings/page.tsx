"use client";

import { daycloseApi } from "@/lib/api";
import { useEffect, useState } from "react";

export default function SettingsPage() {
  const [rate, setRate] = useState(22);
  const [expenses, setExpenses] = useState(150);
  const [nfPct, setNfPct] = useState(0);
  const [presets, setPresets] = useState<string[]>(["Implantação"]);
  const [newPreset, setNewPreset] = useState("");
  const [msg, setMsg] = useState<string | null>(null);

  useEffect(() => {
    daycloseApi.settings().then((s) => {
      setRate(s.hourlyRateNormal);
      setExpenses(s.fixedExpenses);
      setNfPct(s.nfTaxPercent ?? 0);
      setPresets(s.projectPresets?.length ? s.projectPresets : [s.defaultProject]);
    });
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
      hourlyRateNormal: rate,
      fixedExpenses: expenses,
      nfTaxPercent: nfPct,
      projectPresets: presets,
    });
    setMsg("Salvo. Projetos aparecem no dia para coluna U do SharePoint.");
    setTimeout(() => setMsg(null), 4000);
  }

  async function poll() {
    const r = await daycloseApi.pollAdo();
    setMsg(`ADO: +${r.added} itens (${r.candidates} candidatos).`);
  }

  return (
    <div className="max-w-lg space-y-6">
      <h1 className="text-3xl font-black text-[#1E1B4B]">Configurações</h1>
      <div className="rounded-3xl border border-violet-100 bg-white p-6 shadow-sm space-y-4">
        <label className="block text-sm font-semibold text-gray-500">
          Hora normal (R$)
          <input
            type="number"
            step="0.01"
            className="mt-1 w-full rounded-xl border border-gray-200 px-3 py-2 font-bold"
            value={rate}
            onChange={(e) => setRate(Number(e.target.value))}
          />
        </label>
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
          <span className="text-xs font-normal text-gray-400 mt-1 block">
            Descontado sobre o valor de serviços na projeção (ex.: impostos / retenção). Use 0 se não aplicar.
          </span>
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
            placeholder="Novo projeto (ex. GMUD UC)"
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
          Despesas reembolsáveis na NF (R$)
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
        {msg && <p className="text-sm text-emerald-700 font-medium">{msg}</p>}
      </div>
      <p className="text-xs text-gray-500 leading-relaxed">
        Pagamento igual à planilha: coluna P com fundo amarelo → dobrado; rateio entre IDs em V–AA; segundo bug → 50%.
        Ponto do dia usa manhã/tarde separadas (almoço 12h–13h ou o que você informar).
      </p>
    </div>
  );
}