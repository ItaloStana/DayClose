/** Bruto = serviços + ajuda de custo (sem descontar NF). Líquido = com NF descontada. */
export function fmtBrl(n: number) {
  return n.toLocaleString("pt-BR", { style: "currency", currency: "BRL" });
}

export function MoneyPair({
  gross,
  net,
  layout = "hero",
}: {
  gross: number;
  net: number;
  layout?: "hero" | "heroDark" | "inline" | "table";
}) {
  if (layout === "inline") {
    return (
      <span className="inline-flex flex-wrap items-baseline gap-x-2 gap-y-0.5">
        <span className="font-black tabular-nums">{fmtBrl(gross)}</span>
        <span className="text-xs font-semibold text-gray-500 tabular-nums">líq. {fmtBrl(net)}</span>
      </span>
    );
  }

  if (layout === "heroDark") {
    return (
      <div className="flex flex-wrap items-end gap-x-4 gap-y-1 text-white">
        <div>
          <p className="text-[10px] font-bold uppercase text-violet-300 mb-0.5">Total (bruto)</p>
          <p className="text-4xl font-black tabular-nums leading-none">{fmtBrl(gross)}</p>
        </div>
        <div className="pb-0.5">
          <p className="text-[10px] font-bold uppercase text-violet-200/80 mb-0.5">Com NF descontada</p>
          <p className="text-xl font-black text-violet-100 tabular-nums">{fmtBrl(net)}</p>
        </div>
      </div>
    );
  }

  if (layout === "table") {
    return (
      <div className="tabular-nums">
        <p className="font-black">{fmtBrl(gross)}</p>
        <p className="text-[11px] font-semibold text-gray-500">líq. {fmtBrl(net)}</p>
      </div>
    );
  }

  return (
    <div className="flex flex-wrap items-end gap-x-4 gap-y-1">
      <div>
        <p className="text-[10px] font-bold uppercase text-gray-400 mb-0.5">Total (bruto)</p>
        <p className="text-3xl font-black tabular-nums leading-none">{fmtBrl(gross)}</p>
      </div>
      <div className="pb-0.5">
        <p className="text-[10px] font-bold uppercase text-gray-400 mb-0.5">Com NF descontada</p>
        <p className="text-xl font-black text-gray-600 tabular-nums">{fmtBrl(net)}</p>
      </div>
    </div>
  );
}