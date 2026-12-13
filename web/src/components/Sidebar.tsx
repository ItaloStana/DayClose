"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { Calendar, Settings, LogOut, CloudDownload } from "lucide-react";
import type { MonthListItem } from "@/lib/api";
import { clearToken, daycloseApi } from "@/lib/api";
import { useState } from "react";

export function Sidebar({ months, currentYm }: { months: MonthListItem[]; currentYm: string }) {
  const pathname = usePathname();
  const [importing, setImporting] = useState(false);

  async function importSp() {
    setImporting(true);
    try {
      const r = await daycloseApi.importSharePoint(currentYm);
      alert(`Importados ${r.importedDays} dias do SharePoint (${currentYm}).`);
      window.location.reload();
    } catch (e) {
      alert(e instanceof Error ? e.message : "Falha ao importar");
    } finally {
      setImporting(false);
    }
  }

  return (
    <aside className="w-64 shrink-0 border-r border-violet-100 bg-white min-h-screen p-5 flex flex-col gap-6">
      <div className="flex items-center gap-2">
        <div className="w-9 h-9 rounded-xl bg-gradient-to-br from-[#7C3AED] to-[#4A148C]" />
        <p className="font-extrabold text-lg tracking-tight text-[#1E1B4B]">
          Day<span className="text-gray-400 font-medium">Close</span>
        </p>
      </div>

      <nav className="flex flex-col gap-1 text-sm font-semibold">
        <p className="text-xs uppercase tracking-wider text-gray-400 mb-2">Meses</p>
        {months.map((m) => {
          const href = `/month/${m.yearMonth}`;
          const active = pathname.includes(m.yearMonth);
          return (
            <Link
              key={m.yearMonth}
              href={href}
              className={`flex items-center justify-between rounded-xl px-3 py-2 transition ${
                active ? "bg-[#F3E8FF] text-[#7C3AED]" : "text-gray-600 hover:bg-gray-50"
              }`}
            >
              <span className="flex items-center gap-2">
                <Calendar size={16} />
                {m.yearMonth}
              </span>
              <span className="text-xs text-gray-400">{m.totalHours}h</span>
            </Link>
          );
        })}
      </nav>

      <div className="mt-auto flex flex-col gap-2">
        <button
          type="button"
          onClick={importSp}
          disabled={importing}
          className="flex items-center gap-2 rounded-xl border border-violet-200 px-3 py-2 text-sm font-bold text-[#7C3AED] hover:bg-[#F3E8FF] disabled:opacity-50"
        >
          <CloudDownload size={16} />
          {importing ? "Importando…" : "Espelhar SharePoint"}
        </button>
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