"use client";

import { ForecastCard } from "@/components/ForecastCard";
import { MonthCalendar } from "@/components/MonthCalendar";
import { daycloseApi, type MonthDetail } from "@/lib/api";
import { MoneyPair } from "@/components/MoneyPair";
import { useEffect, useState } from "react";
import { useParams } from "next/navigation";

export default function MonthPage() {
  const params = useParams();
  const workbookId = Number(params.workbookId);
  const ym = params.ym as string;
  const [data, setData] = useState<MonthDetail | null>(null);
  const [err, setErr] = useState<string | null>(null);

  useEffect(() => {
    if (!workbookId) return;
    daycloseApi
      .month(workbookId, ym)
      .then(setData)
      .catch((e) => setErr(e instanceof Error ? e.message : "Erro"));
  }, [workbookId, ym]);

  if (err) return <p className="text-red-600">{err}</p>;
  if (!data) return <p className="text-gray-400">Carregando mês…</p>;

  return (
    <div className="max-w-5xl mx-auto space-y-8">
      <header className="space-y-3">
        <h1 className="text-3xl font-black text-[#1E1B4B] tracking-tight">{ym}</h1>
        <p className="text-gray-500 font-medium">Calendário espelhando SharePoint (P amarelo) + projeção com 2º bug 50%.</p>
        <div className="flex flex-wrap gap-3">
          <div className="rounded-2xl bg-[#F3E8FF] px-4 py-2">
            <p className="text-[10px] font-bold uppercase text-[#7C3AED]">Entregas no mês</p>
            <p className="text-xl font-black text-[#1E1B4B]">{data.monthTaskCount}</p>
            <p className="text-xs text-gray-500">tasks/bugs (V–AA + ADO)</p>
          </div>
          <div className="rounded-2xl bg-emerald-50 px-4 py-2">
            <p className="text-[10px] font-bold uppercase text-emerald-800">Horas (P)</p>
            <p className="text-xl font-black text-emerald-900">{data.forecast.totalHoursText}</p>
          </div>
          <div className="rounded-2xl border border-violet-100 bg-white px-4 py-3 min-w-[200px]">
            <p className="text-[10px] font-bold uppercase text-[#7C3AED] mb-1">Valores do mês</p>
            <MoneyPair
              gross={data.forecast.invoiceGross ?? data.forecast.servicesValue + data.forecast.fixedExpenses}
              net={data.forecast.invoiceTotal}
              layout="inline"
            />
          </div>
        </div>
      </header>
      <div className="grid lg:grid-cols-3 gap-8">
        <div className="lg:col-span-2 rounded-3xl border border-violet-100 bg-white p-6 shadow-sm">
          <MonthCalendar workbookId={workbookId} yearMonth={ym} days={data.days} />
        </div>
        <ForecastCard forecast={data.forecast} />
      </div>
      {data.forecast.yellowDays.length > 0 && (
        <div className="rounded-2xl bg-[#FEF9C3]/40 border border-yellow-200 p-4 text-sm">
          <p className="font-bold text-yellow-900 mb-2">Dias com P amarelo</p>
          <ul className="flex flex-wrap gap-2">
            {data.forecast.yellowDays.map((d) => (
              <li key={d} className="bg-white/80 px-2 py-1 rounded-lg text-yellow-900 font-semibold text-xs">
                {d}
              </li>
            ))}
          </ul>
        </div>
      )}
    </div>
  );
}