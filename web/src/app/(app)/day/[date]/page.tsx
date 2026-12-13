"use client";

import { daycloseApi } from "@/lib/api";
import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useState } from "react";
import { ArrowLeft, Save } from "lucide-react";

type ClosedItem = {
  wiId: number;
  title: string;
  workItemType: string;
  completedWork?: number;
  isEstimativa: boolean;
};

export default function DayPage() {
  const params = useParams();
  const date = params.date as string;
  const [start, setStart] = useState("");
  const [end, setEnd] = useState("");
  const [breakMin, setBreakMin] = useState(60);
  const [items, setItems] = useState<ClosedItem[]>([]);
  const [spHours, setSpHours] = useState<number | null>(null);
  const [doubled, setDoubled] = useState(false);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    daycloseApi.day(date).then((d) => {
      setStart((d.startTime as string) ?? "");
      setEnd((d.endTime as string) ?? "");
      setBreakMin((d.breakMinutes as number) ?? 60);
      setSpHours(d.sharePointHours as number | null);
      setDoubled(!!d.sharePointDoubled);
      setItems((d.closedItems as ClosedItem[]) ?? []);
    });
  }, [date]);

  async function save() {
    setSaving(true);
    try {
      await daycloseApi.saveDay(date, { startTime: start, endTime: end, breakMinutes: breakMin });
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
        <p className={`text-sm font-bold rounded-xl px-3 py-2 inline-block ${doubled ? "bg-[#FEF9C3] text-yellow-900" : "bg-gray-100 text-gray-600"}`}>
          SharePoint: {spHours.toFixed(2)}h{doubled ? " (hora dobrada)" : ""}
        </p>
      )}
      <div className="grid sm:grid-cols-3 gap-4 rounded-3xl border border-violet-100 bg-white p-6 shadow-sm">
        <label className="text-sm font-semibold text-gray-500">
          Início
          <input
            className="mt-1 w-full rounded-xl border border-gray-200 px-3 py-2 font-bold text-[#1E1B4B]"
            placeholder="09:00"
            value={start}
            onChange={(e) => setStart(e.target.value)}
          />
        </label>
        <label className="text-sm font-semibold text-gray-500">
          Fim
          <input
            className="mt-1 w-full rounded-xl border border-gray-200 px-3 py-2 font-bold text-[#1E1B4B]"
            placeholder="18:00"
            value={end}
            onChange={(e) => setEnd(e.target.value)}
          />
        </label>
        <label className="text-sm font-semibold text-gray-500">
          Intervalo (min)
          <input
            type="number"
            className="mt-1 w-full rounded-xl border border-gray-200 px-3 py-2 font-bold text-[#1E1B4B]"
            value={breakMin}
            onChange={(e) => setBreakMin(Number(e.target.value))}
          />
        </label>
        <button
          type="button"
          onClick={save}
          disabled={saving}
          className="sm:col-span-3 flex items-center justify-center gap-2 rounded-2xl bg-[#7C3AED] text-white font-black py-3 hover:bg-[#6D28D9] disabled:opacity-50"
        >
          <Save size={18} /> {saving ? "Salvando…" : "Salvar ponto"}
        </button>
      </div>
      <section className="rounded-3xl border border-violet-100 bg-white p-6 shadow-sm">
        <h2 className="font-black text-lg mb-4">Fechados no ADO</h2>
        <ul className="space-y-3">
          {items.length === 0 && <li className="text-gray-400 text-sm">Nenhum item ainda — use poll ADO ou aguarde o job.</li>}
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