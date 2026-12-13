"use client";

import { daycloseApi } from "@/lib/api";
import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useMemo, useState } from "react";
import { ArrowLeft, CloudUpload, Save } from "lucide-react";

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
  const workbookId = Number(params.workbookId);
  const date = params.date as string;
  const [start, setStart] = useState("");
  const [lunchOut, setLunchOut] = useState("12:00");
  const [lunchIn, setLunchIn] = useState("13:00");
  const [end, setEnd] = useState("");
  const [items, setItems] = useState<ClosedItem[]>([]);
  const [spHours, setSpHours] = useState<number | null>(null);
  const [doubled, setDoubled] = useState(false);
  const [saving, setSaving] = useState(false);
  const [pushing, setPushing] = useState(false);
  const [projectPresets, setProjectPresets] = useState<string[]>(["Implantação"]);
  const [project, setProject] = useState("");
  const [sentAt, setSentAt] = useState<string | null>(null);
  const [msLogin, setMsLogin] = useState<{
    flowId: string;
    userCode: string;
    verificationUri: string;
    message: string;
  } | null>(null);

  const segments = useMemo(
    () => previewSegments(start, lunchOut, lunchIn, end),
    [start, lunchOut, lunchIn, end],
  );

  useEffect(() => {
    if (!workbookId) return;
    Promise.all([daycloseApi.day(workbookId, date), daycloseApi.settings()]).then(([d, s]) => {
      const presets = s.projectPresets?.length ? s.projectPresets : [s.defaultProject];
      setProjectPresets(presets);
      setStart((d.startTime as string) ?? "");
      setLunchOut((d.lunchOutTime as string) || "12:00");
      setLunchIn((d.lunchInTime as string) || "13:00");
      setEnd((d.endTime as string) ?? "");
      setProject((d.projectName as string) || presets[0] || s.defaultProject);
      setSentAt((d.sharePointSentAt as string) ?? null);
      setSpHours(d.sharePointHours as number | null);
      setDoubled(!!d.sharePointDoubled);
      setItems((d.closedItems as ClosedItem[]) ?? []);
    });
  }, [workbookId, date]);

  async function save() {
    setSaving(true);
    try {
      await daycloseApi.saveDay(workbookId, date, {
        startTime: start,
        lunchOutTime: lunchOut,
        lunchInTime: lunchIn,
        endTime: end,
        breakMinutes: 0,
        projectName: project,
      });
    } finally {
      setSaving(false);
    }
  }

  async function pushSharePoint() {
    if (!confirm(`Enviar ${date} para SharePoint?\nP = total; V = IDs ADO; U = ${project}`)) return;
    setPushing(true);
    try {
      await save();
      const r = await daycloseApi.pushSharePoint(workbookId, date);
      setSentAt(new Date().toISOString());
      alert(`Enviado! P ≈ ${r.punchHours ?? "?"}h · projeto ${r.project ?? project}`);
    } catch (e) {
      const err = e as Error & { needsMicrosoftLogin?: boolean; flowId?: string; userCode?: string; verificationUri?: string };
      if (err.needsMicrosoftLogin && err.flowId) {
        setMsLogin({
          flowId: err.flowId,
          userCode: err.userCode ?? "",
          verificationUri: err.verificationUri ?? "https://microsoft.com/devicelogin",
          message: err.message,
        });
        return;
      }
      alert(err instanceof Error ? err.message : "Falha ao enviar");
    } finally {
      setPushing(false);
    }
  }

  async function confirmMicrosoft() {
    if (!msLogin) return;
    try {
      await daycloseApi.completeMicrosoftLogin(msLogin.flowId);
      setMsLogin(null);
      await pushSharePoint();
    } catch (e) {
      alert(e instanceof Error ? e.message : "Login Microsoft falhou");
    }
  }

  const ym = date.slice(0, 7);

  return (
    <div className="max-w-3xl mx-auto space-y-6">
      <Link href={`/w/${workbookId}/month/${ym}`} className="inline-flex items-center gap-2 text-sm font-bold text-[#7C3AED]">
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
        Colunas SharePoint E–H; <strong>U</strong> = projeto; <strong>P (Total)</strong> = manhã + tarde.
        {sentAt && (
          <span className="block mt-1 text-emerald-700 font-semibold">
            Último envio: {new Date(sentAt).toLocaleString("pt-BR")}
          </span>
        )}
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

        <div>
          <p className="text-xs font-bold uppercase tracking-wider text-[#7C3AED] mb-2">Projeto (coluna U)</p>
          <div className="flex flex-wrap gap-2">
            {projectPresets.map((p) => (
              <button
                key={p}
                type="button"
                onClick={() => setProject(p)}
                className={`rounded-xl px-3 py-2 text-sm font-bold border transition ${
                  project === p
                    ? "bg-[#7C3AED] text-white border-[#7C3AED]"
                    : "border-violet-200 text-gray-600 hover:bg-[#F3E8FF]"
                }`}
              >
                {p}
              </button>
            ))}
          </div>
          <input
            className="mt-3 w-full rounded-xl border border-gray-200 px-3 py-2 text-sm font-semibold"
            placeholder="Outro projeto (opcional)"
            value={projectPresets.includes(project) ? "" : project}
            onChange={(e) => setProject(e.target.value)}
          />
          <p className="text-xs text-gray-400 mt-1">Cadastre presets em Configurações.</p>
        </div>

        <div className="grid sm:grid-cols-2 gap-3">
          <button
            type="button"
            onClick={save}
            disabled={saving}
            className="flex items-center justify-center gap-2 rounded-2xl bg-[#7C3AED] text-white font-black py-3 hover:bg-[#6D28D9] disabled:opacity-50"
          >
            <Save size={18} /> {saving ? "Salvando…" : "Salvar ponto"}
          </button>
          <button
            type="button"
            onClick={pushSharePoint}
            disabled={pushing}
            className="flex items-center justify-center gap-2 rounded-2xl border-2 border-[#7C3AED] text-[#7C3AED] font-black py-3 hover:bg-[#F3E8FF] disabled:opacity-50"
          >
            <CloudUpload size={18} /> {pushing ? "Enviando…" : "Enviar SharePoint"}
          </button>
        </div>
      </div>

      {msLogin && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <div className="max-w-md w-full rounded-3xl bg-white p-6 shadow-xl space-y-4">
            <h2 className="text-xl font-black text-[#1E1B4B]">Login Microsoft</h2>
            <p className="text-sm text-gray-600">{msLogin.message}</p>
            <p className="text-3xl font-black tracking-widest text-center text-[#7C3AED]">{msLogin.userCode}</p>
            <a
              href={msLogin.verificationUri}
              target="_blank"
              rel="noreferrer"
              className="block text-center text-sm font-bold text-[#7C3AED] underline"
            >
              {msLogin.verificationUri}
            </a>
            <p className="text-xs text-gray-500">Depois de autorizar, clique em Continuar.</p>
            <div className="flex gap-2">
              <button
                type="button"
                className="flex-1 rounded-xl border border-gray-200 py-2 font-bold"
                onClick={() => setMsLogin(null)}
              >
                Cancelar
              </button>
              <button
                type="button"
                className="flex-1 rounded-xl bg-[#7C3AED] text-white py-2 font-black"
                onClick={confirmMicrosoft}
              >
                Continuar
              </button>
            </div>
          </div>
        </div>
      )}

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