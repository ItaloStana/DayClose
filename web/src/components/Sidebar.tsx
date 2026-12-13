"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { Calendar, Settings, LogOut, ChevronDown, ChevronRight, FileSpreadsheet, LayoutDashboard } from "lucide-react";
import type { WorkbookSidebar } from "@/lib/api";
import { clearToken } from "@/lib/api";
import { setActiveWorkbookId } from "@/lib/workbookStorage";
import { useState } from "react";

export function Sidebar({ workbooks }: { workbooks: WorkbookSidebar[] }) {
  const pathname = usePathname();
  const wbMatch = pathname.match(/\/w\/(\d+)/);
  const activeWorkbookId = wbMatch ? Number(wbMatch[1]) : workbooks[0]?.id;
  const monthMatch = pathname.match(/\/month\/([\d-]+)/);
  const activeYm = monthMatch?.[2];
  const dashboardActive = pathname.includes("/dashboard");
  const [openIds, setOpenIds] = useState<Set<number>>(() => {
    const s = new Set<number>();
    if (activeWorkbookId) s.add(activeWorkbookId);
    else if (workbooks[0]) s.add(workbooks[0].id);
    return s;
  });

  function toggle(id: number) {
    setOpenIds((prev) => {
      const next = new Set(prev);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
  }

  return (
    <aside className="w-72 shrink-0 border-r border-violet-100 bg-white min-h-screen p-5 flex flex-col gap-6 overflow-y-auto">
      <div className="flex items-center gap-2">
        <div className="w-9 h-9 rounded-xl bg-gradient-to-br from-[#7C3AED] to-[#4A148C]" />
        <p className="font-extrabold text-lg tracking-tight text-[#1E1B4B]">
          Day<span className="text-gray-400 font-medium">Close</span>
        </p>
      </div>

      <nav className="flex flex-col gap-2 text-sm font-semibold flex-1">
        <p className="text-xs uppercase tracking-wider text-gray-400 mb-1">Planilhas</p>
        {workbooks.length === 0 && (
          <p className="text-xs text-gray-400 px-2">
            Nenhuma planilha. Adicione em{" "}
            <Link href="/settings" className="text-[#7C3AED] underline">
              Configurações
            </Link>
            .
          </p>
        )}
        {workbooks.map((wb) => {
          const open = openIds.has(wb.id);
          const isDash = dashboardActive && activeWorkbookId === wb.id;
          return (
            <div key={wb.id} className="rounded-xl border border-violet-50 overflow-hidden">
              <button
                type="button"
                onClick={() => toggle(wb.id)}
                className="w-full flex items-center gap-2 px-3 py-2 text-left text-[#1E1B4B] hover:bg-[#FAF5FF]"
              >
                {open ? <ChevronDown size={16} className="text-[#7C3AED]" /> : <ChevronRight size={16} />}
                <FileSpreadsheet size={16} className="text-[#7C3AED] shrink-0" />
                <span className="truncate font-bold">{wb.title}</span>
              </button>
              {open && (
                <div className="pb-2 px-2 flex flex-col gap-2">
                  <Link
                    href={`/w/${wb.id}/dashboard`}
                    onClick={() => setActiveWorkbookId(wb.id)}
                    className={`flex items-center gap-3 rounded-2xl px-4 py-3 font-black transition shadow-sm ${
                      isDash
                        ? "bg-gradient-to-r from-[#7C3AED] to-[#5B21B6] text-white shadow-violet-200"
                        : "bg-[#F3E8FF] text-[#5B21B6] hover:bg-[#EDE9FE] border border-violet-200"
                    }`}
                  >
                    <LayoutDashboard size={22} className="shrink-0" />
                    <span className="text-base tracking-tight">Dashboard</span>
                  </Link>
                  <p className="text-[10px] font-bold uppercase text-gray-400 px-2 pt-1">Meses</p>
                  {wb.months.length === 0 && (
                    <p className="text-[11px] text-gray-400 px-3 py-1">Sem abas yyyy-MM detectadas.</p>
                  )}
                  {wb.months.map((m) => {
                    const href = `/w/${wb.id}/month/${m.yearMonth}`;
                    const active = activeWorkbookId === wb.id && activeYm === m.yearMonth;
                    return (
                      <Link
                        key={m.yearMonth}
                        href={href}
                        onClick={() => setActiveWorkbookId(wb.id)}
                        className={`flex items-center justify-between rounded-lg px-3 py-1.5 ml-1 transition ${
                          active ? "bg-[#F3E8FF] text-[#7C3AED]" : "text-gray-600 hover:bg-gray-50"
                        }`}
                      >
                        <span className="flex items-center gap-2 text-xs">
                          <Calendar size={14} />
                          {m.yearMonth}
                        </span>
                        <span className="text-[10px] text-gray-400">{m.totalHours}h</span>
                      </Link>
                    );
                  })}
                </div>
              )}
            </div>
          );
        })}
      </nav>

      <div className="mt-auto flex flex-col gap-2">
        <Link
          href="/settings"
          className="flex items-center gap-2 rounded-xl px-3 py-2 text-sm font-semibold text-gray-600 hover:bg-gray-50"
        >
          <Settings size={16} />
          Configurações
        </Link>
        <button
          type="button"
          onClick={() => {
            clearToken();
            window.location.href = "/login";
          }}
          className="flex items-center gap-2 rounded-xl px-3 py-2 text-sm font-semibold text-gray-500 hover:bg-gray-50"
        >
          <LogOut size={16} />
          Sair
        </button>
      </div>
    </aside>
  );
}