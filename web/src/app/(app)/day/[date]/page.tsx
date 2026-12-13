"use client";

import { daycloseApi } from "@/lib/api";
import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useMemo, useState } from "react";
import { ArrowLeft, Save } from "lucide-react";

type ClosedItem = {
  wiId: number;
  title: string;
  workItemType: string;
  completedWork?: number;
  isEstimativa: boolean;
};

function previewSegments(start: string, lunchOut: string, lunchIn: string, end: string) {
  const parse = (t: string) => {
    const p = t.trim().split(":");
    if (p.length < 2) return null;
    const h = Number(p[0]);
    const m = Number(p[1]);
    if (Number.isNaN(h) || Number.isNaN(m)) return null;
    return h * 60 + m;
  };
  const s = parse(start);
  const lo = parse(lunchOut);
  const li = parse(lunchIn);
  const e = parse(end);
  if (s === null || lo === null || li === null || e === null) return null;
  if (lo <= s || li <= lo || e <= li) return null;
  const fmt = (min: number) => `${Math.floor(min / 60)}:${String(min % 60).padStart(2, "0")}`;
  const morning = lo - s;
  const afternoon = e - li;
  return { morning: fmt(morning), afternoon: fmt(afternoon), total: fmt(morning + afternoon) };
}

export default function DayPage() {
  const params = useParams();
  const date = params.date as string;
  const [start, setStart] = useState("");
  const [lunchOut, setLunchOut] = useState("12:00");
  const [lunchIn, setLunchIn] = useState("13:00");
  const [end, setEnd] = useState("");
  const [items, setItems] = useState<ClosedItem[]>([]);
  const [spHours, setSpHours] = useState<number | null>(null);
  const [doubled, setDoubled] = useState(false);
  const [saving, setSaving] = useState(false);

  const segments = useMemo(
    () => previewSegments(start, lunchOut, lunchIn, end),
    [start, lunchOut, lunchIn, end],
  );

  useEffect(() => {
    daycloseApi.day(date).then((d) => {
      setStart((d.startTime as string) ?? "");
      setLunchOut((d.lunchOutTime as string) || "12:00");
      setLunchIn((d.lunchInTime as string) || "13:00");
      setEnd((d.endTime as string) ?? "");
      setSpHours(d.sharePointHours as number | null);
      setDoubled(!!d.sharePointDoubled);
      setItems((d.closedItems as ClosedItem[]) ?? []);
    });
  }, [date]);

  async function save() {
    setSaving(true);
    try {
      await daycloseApi.saveDay(date, {
        startTime: start,
        lunchOutTime: lunchOut,
        lunchInTime: lunchIn,
        endTime: end,
        breakMinutes: 0,
      });
    } finally {
      setSaving(false);
    }
  }

  const ym = date.slice(0, 7);

  return (
    <div className="max-w-3xl mx-auto space-y-6">
      <Link href={`/month/${ym}`} className="inline-flex items-center gap-2 text-sm font-bold text-[#7C3AED]">
        <ArrowLeft size={16} /> Voltar ao mês
      </Link>
      <h1 className="text-3xl font-black text-[#1E1B4B]">{date}</h1>
      {spHours != null && (
        <p
          className={`text-sm font-bold rounded-xl px-3 py-2 inline-block ${doubled ? "bg-[#FEF9C3] text-yellow-900" : "bg-gray-100 text-gray-600"}`}
        >
          SharePoint: {spHours.toFixed(2)}h{doubled ? " (hora dobrada)" : ""}
        </p>
      )}

      <p className="text-sm text-gray-500 leading-relaxed">
        Igual à planilha: <strong>Manhã</strong> (entrada → saída almoço), <strong>Tarde</strong> (volta almoço → fim).
        Colunas SharePoint E–H; coluna <strong>P (Total)</strong> = manhã + tarde.
      </p>

      <div className="rounded-3xl border border-violet-100 bg-white p-6 shadow-sm space-y-5">
        <div>
          <p className="text-xs font-bold uppercase tracking-wider text-[#7C3AED] mb-3">Manhã</p>
          <div className="grid sm:grid-cols-2 gap-4">
            <label className="text-sm font-semibold text-gray-500">
              Entrada (E)
              <input
                className="mt-1 w-full rounded-xl border border-gray-200 px-3 py-2 font-bold text-[#1E1B4B]"
                placeholder="08:30"
                value={start}
                onChange={(e) => setStart(e.target.value)}
              />
            </label>
            <label className="text-sm font-semibold text-gray-500">
              Saída para almoço (F)
              <input
                className="mt-1 w-full rounded-xl border border-gray-200 px-3 py-2 font-bold text-[#1E1B4B]"
                placeholder="12:00"
                value={lunchOut}
                onChange={(e) => setLunchOut(e.target.value)}
              />
            </label>
          </div>
        </div>

        <div>
          <p className="text-xs font-bold uppercase tracking-wider text-[#7C3AED] mb-3">Almoço</p>
          <div className="grid sm:grid-cols-2 gap-4">
            <label className="text-sm font-semibold text-gray-500">
              Retorno do almoço (G)
              <input
                className="mt-1 w-full rounded-xl border border-gray-200 px-3 py-2 font-bold text-[#1E1B4B]"
                placeholder="13:00"
                value={lunchIn}
                onChange={(e) => setLunchIn(e.target.value)}
              />
            </label>
            <label className="text-sm font-semibold text-gray-500">
              Fim do dia (H)
              <input
                className="mt-1 w-full rounded-xl border border-gray-200 px-3 py-2 font-bold text-[#1E1B4B]"
                placeholder="19:00"
                value={end}
                onChange={(e) => setEnd(e.target.value)}
              />
            </label>
          </div>
        </div>

        {segments && (
          <p className="text-sm font-semibold text-emerald-800 bg-emerald-50 rounded-xl px-4 py-3">
            Manhã {segments.morning} + tarde {segments.afternoon} = <span className="font-black">total {segments.total}</span> (vai para P)
          </p>
        )}

        <button
          type="button"
          onClick={save}
          disabled={saving}
          className="w-full flex items-center justify-center gap-2 rounded-2xl bg-[#7C3AED] text-white font-black py-3 hover:bg-[#6D28D9] disabled:opacity-50"
        >
          <Save size={18} /> {saving ? "Salvando…" : "Salvar ponto"}
        </button>
      </div>

      <section className="rounded-3xl border border-violet-100 bg-white p-6 shadow-sm">
        <h2 className="font-black text-lg mb-4">Fechados no ADO</h2>
        <ul className="space-y-3">
          {items.length === 0 && (
            <li className="text-gray-400 text-sm">Nenhum item ainda — use poll ADO ou aguarde o job.</li>
          )}
          {items.map((i) => (
            <li key={i.wiId} className="flex justify-between gap-4 border-b border-gray-50 pb-2 text-sm">
              <span className={i.isEstimativa ? "font-bold text-[#7C3AED]" : "font-semibold text-gray-800"}>
                #{i.wiId} {i.title}
              </span>
              <span className="text-gray-400 shrink-0">
                {i.workItemType} · CW {i.completedWork ?? "—"}
              </span>
            </li>
          ))}
        </ul>
      </section>
    </div>
  );
}