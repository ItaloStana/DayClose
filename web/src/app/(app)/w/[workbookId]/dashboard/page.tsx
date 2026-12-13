"use client";

import { daycloseApi, type DashboardMonthRow, type DashboardPayload } from "@/lib/api";
import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useMemo, useState } from "react";
import { setActiveWorkbookId } from "@/lib/workbookStorage";
import { MoneyPair } from "@/components/MoneyPair";

type Scope = "last3" | "last6" | "ytd";

function filterMonths(all: DashboardMonthRow[], scope: Scope, year: number) {
  const sorted = [...all].sort((a, b) => a.yearMonth.localeCompare(b.yearMonth));
  if (scope === "last3") return sorted.slice(-3);
  if (scope === "last6") return sorted.slice(-6);
  return sorted.filter((m) => m.yearMonth.startsWith(`${year}-`));
}

function periodLabel(scope: Scope, year: number) {
  if (scope === "last3") return "Últimos 3 meses";
  if (scope === "last6") return "Últimos 6 meses";
  return `Desde janeiro de ${year}`;
}

export default function DashboardPage() {
  const params = useParams();
  const workbookId = Number(params.workbookId);
  const [scope, setScope] = useState<Scope>("last3");
  const [year, setYear] = useState(new Date().getFullYear());
  const [data, setData] = useState<DashboardPayload | null>(null);
  const [err, setErr] = useState<string | null>(null);

  useEffect(() => {
    if (!workbookId) return;
    setActiveWorkbookId(workbookId);
    daycloseApi
      .dashboard(workbookId)
      .then(setData)
      .catch((e) => setErr(e instanceof Error ? e.message : "Erro"));
  }, [workbookId]);

  const view = useMemo(() => {
    if (!data) return null;
    const months = filterMonths(data.allMonths, scope, year);
    const periodTotalGross = months.reduce((s, m) => s + (m.invoiceGross ?? m.invoiceTotal), 0);
    const periodTotalInvoice = months.reduce((s, m) => s + m.invoiceTotal, 0);
    const periodTaskCount = months.reduce((s, m) => s + m.taskCount, 0);
    const highestMonth =
      months.length > 0
        ? [...months].sort(
            (a, b) => (b.invoiceGross ?? b.invoiceTotal) - (a.invoiceGross ?? a.invoiceTotal),
          )[0]
        : null;
    const lowestMonth =
      months.length > 1
        ? [...months].sort(
            (a, b) => (a.invoiceGross ?? a.invoiceTotal) - (b.invoiceGross ?? b.invoiceTotal),
          )[0]
        : null;
    if (
      highestMonth &&
      lowestMonth &&
      (highestMonth.invoiceGross ?? highestMonth.invoiceTotal) ===
        (lowestMonth.invoiceGross ?? lowestMonth.invoiceTotal)
    )
      return {
        months,
        periodTotalGross,
        periodTotalInvoice,
        periodTaskCount,
        highestMonth,
        lowestMonth: null as DashboardMonthRow | null,
        periodLabel: periodLabel(scope, year),
      };
    return {
      months,
      periodTotalGross,
      periodTotalInvoice,
      periodTaskCount,
      highestMonth,
      lowestMonth,
      periodLabel: periodLabel(scope, year),
    };
  }, [data, scope, year]);

  if (err) return <p className="text-red-600">{err}</p>;
  if (!data || !view) return <p className="text-gray-400">Carregando dashboard…</p>;

  const rowGross = (m: DashboardMonthRow) => m.invoiceGross ?? m.invoiceTotal;

  return (
    <div className="max-w-4xl mx-auto space-y-8">
      <header className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <p className="text-xs font-bold uppercase text-[#7C3AED]">{data.workbookTitle}</p>
          <h1 className="text-3xl font-black text-[#1E1B4B]">Dashboard</h1>
        </div>
        <div className="flex flex-wrap gap-2 items-center">
          <select
            className="rounded-xl border border-gray-200 px-3 py-2 text-sm font-bold disabled:opacity-40"
            value={year}
            disabled={scope !== "ytd"}
            onChange={(e) => setYear(Number(e.target.value))}
          >
            {[year, year - 1].map((y) => (
              <option key={y} value={y}>
                {y}
              </option>
            ))}
          </select>
          {(["last3", "last6", "ytd"] as const).map((s) => (
            <button
              key={s}
              type="button"
              onClick={() => setScope(s)}
              className={`rounded-xl px-3 py-2 text-sm font-bold ${
                scope === s ? "bg-[#7C3AED] text-white" : "border border-violet-200 text-[#7C3AED]"
              }`}
            >
              {s === "last3" ? "3 meses" : s === "last6" ? "6 meses" : "Desde janeiro"}
            </button>
          ))}
        </div>
      </header>

      <section className="rounded-3xl border border-[#7C3AED]/20 bg-[#1E1B4B] text-white p-6 shadow-lg">
        <p className="text-xs font-bold uppercase text-violet-300 mb-1">Total no período — {view.periodLabel}</p>
        <MoneyPair gross={view.periodTotalGross} net={view.periodTotalInvoice} layout="heroDark" />
        <p className="text-sm text-violet-200 mt-3">{view.periodTaskCount} entregas no período</p>
      </section>

      {data.currentMonth && (
        <section className="rounded-3xl border-2 border-[#7C3AED]/30 bg-gradient-to-br from-[#F3E8FF] to-white p-6 shadow-sm">
          <p className="text-xs font-bold uppercase text-[#7C3AED] mb-1">Mês vigente ({data.currentMonth.yearMonth})</p>
          <MoneyPair
            gross={rowGross(data.currentMonth)}
            net={data.currentMonth.invoiceTotal}
            layout="hero"
          />
          <p className="text-sm text-gray-600 mt-2">
            {data.currentMonth.hoursText} · {data.currentMonth.taskCount} entregas
          </p>
          <Link
            href={`/w/${workbookId}/month/${data.currentMonth.yearMonth}`}
            className="inline-block mt-3 text-sm font-bold text-[#7C3AED] underline"
          >
            Abrir calendário do mês
          </Link>
        </section>
      )}

      <UsageGrid months={view.months} workbookId={workbookId} />

      {(view.highestMonth || view.lowestMonth) && (
        <div className="grid sm:grid-cols-2 gap-4">
          {view.highestMonth && <HighlightCard label="Maior mês (bruto)" row={view.highestMonth} tone="emerald" />}
          {view.lowestMonth && <HighlightCard label="Menor mês (bruto)" row={view.lowestMonth} tone="amber" />}
        </div>
      )}
    </div>
  );
}

function UsageGrid({ months, workbookId }: { months: DashboardMonthRow[]; workbookId: number }) {
  if (months.length === 0)
    return <p className="text-gray-400">Sem meses com dados neste período. Importe o SharePoint em Configurações.</p>;

  return (
    <div className="rounded-3xl border border-violet-100 bg-white overflow-hidden shadow-sm">
      <table className="w-full text-sm">
        <thead className="bg-[#FAF5FF] text-left text-xs font-bold uppercase text-gray-500">
          <tr>
            <th className="px-4 py-3">Mês</th>
            <th className="px-4 py-3">Total · líquido</th>
            <th className="px-4 py-3">Horas</th>
            <th className="px-4 py-3">R$/h</th>
            <th className="px-4 py-3">Entregas</th>
          </tr>
        </thead>
        <tbody>
          {months.map((m) => (
            <tr key={m.yearMonth} className="border-t border-gray-50 hover:bg-gray-50/80">
              <td className="px-4 py-3 font-bold">
                <Link href={`/w/${workbookId}/month/${m.yearMonth}`} className="text-[#7C3AED] hover:underline">
                  {m.yearMonth}
                </Link>
              </td>
              <td className="px-4 py-3">
                <MoneyPair gross={m.invoiceGross ?? m.invoiceTotal} net={m.invoiceTotal} layout="table" />
              </td>
              <td className="px-4 py-3">{m.hoursText}</td>
              <td className="px-4 py-3 text-gray-600">
                {m.hourlyRate.toLocaleString("pt-BR", { style: "currency", currency: "BRL" })}
              </td>
              <td className="px-4 py-3 font-semibold text-[#5B21B6]">{m.taskCount}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function HighlightCard({
  label,
  row,
  tone,
}: {
  label: string;
  row: DashboardMonthRow;
  tone: "emerald" | "amber";
}) {
  const box = tone === "emerald" ? "bg-emerald-50 border-emerald-200" : "bg-amber-50 border-amber-200";
  const gross = row.invoiceGross ?? row.invoiceTotal;
  return (
    <div className={`rounded-2xl border p-4 ${box}`}>
      <p className="text-xs font-bold uppercase opacity-70">{label}</p>
      <p className="text-lg font-black">{row.yearMonth}</p>
      <div className="mt-2">
        <MoneyPair gross={gross} net={row.invoiceTotal} layout="hero" />
      </div>
      <p className="text-sm mt-1 opacity-80">
        {row.hoursText} · {row.taskCount} entregas
      </p>
    </div>
  );
}