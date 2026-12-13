"use client";

import Link from "next/link";
import type { DayCalendar } from "@/lib/api";

const statusStyle: Record<string, string> = {
  vazio: "bg-gray-100 text-gray-400 border-gray-200",
  ok: "bg-emerald-50 text-emerald-800 border-emerald-200",
  gap: "bg-amber-50 text-amber-900 border-amber-200",
  dobrado: "bg-[#FEF9C3] text-[#854D0E] border-yellow-300",
};

export function MonthCalendar({
  workbookId,
  yearMonth,
  days,
}: {
  workbookId: number;
  yearMonth: string;
  days: DayCalendar[];
}) {
  const [y, m] = yearMonth.split("-").map(Number);
  const first = new Date(y, m - 1, 1);
  const startPad = (first.getDay() + 6) % 7;
  const dim = new Date(y, m, 0).getDate();
  const byDay = new Map(days.map((d) => [d.day, d]));
  const cells: (number | null)[] = [
    ...Array.from({ length: startPad }, () => null),
    ...Array.from({ length: dim }, (_, i) => i + 1),
  ];
  while (cells.length % 7 !== 0) cells.push(null);

  return (
    <div>
      <div className="grid grid-cols-7 gap-2 text-center text-xs font-bold text-gray-400 mb-2">
        {["Seg", "Ter", "Qua", "Qui", "Sex", "Sáb", "Dom"].map((d) => (
          <div key={d}>{d}</div>
        ))}
      </div>
      <div className="grid grid-cols-7 gap-2">
        {cells.map((day, i) => {
          if (day === null) return <div key={`e-${i}`} />;
          const info = byDay.get(day);
          const date = `${yearMonth}-${String(day).padStart(2, "0")}`;
          const st = info?.doubled ? "dobrado" : info?.status ?? "vazio";
          return (
            <Link
              key={date}
              href={`/w/${workbookId}/day/${date}`}
              className={`rounded-2xl border p-2 min-h-[72px] flex flex-col items-start gap-1 text-left transition hover:shadow-md hover:-translate-y-0.5 ${statusStyle[st] ?? statusStyle.vazio}`}
            >
              <span className="text-sm font-black">{day}</span>
              <span className="flex flex-col gap-0.5 w-full">
                {info && info.hours > 0 && (
                  <span className="text-[10px] font-bold opacity-80">{info.hours.toFixed(1)}h</span>
                )}
                {info && info.taskCount > 0 && (
                  <span className="text-[10px] font-black text-[#7C3AED]">{info.taskCount} entrega{info.taskCount > 1 ? "s" : ""}</span>
                )}
              </span>
            </Link>
          );
        })}
      </div>
    </div>
  );
}