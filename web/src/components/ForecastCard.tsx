import type { MonthForecast } from "@/lib/api";
import { fmtBrl, MoneyPair } from "@/components/MoneyPair";

export function ForecastCard({ forecast }: { forecast: MonthForecast }) {
  const gross = forecast.invoiceGross ?? forecast.servicesValue + forecast.fixedExpenses;
  return (
    <div className="rounded-3xl border border-violet-100 bg-white p-6 shadow-sm shadow-violet-100/50">
      <p className="text-xs font-bold uppercase tracking-wider text-[#7C3AED] mb-3">Projeção NF</p>
      <MoneyPair gross={gross} net={forecast.invoiceTotal} layout="hero" />
      <p className="text-sm text-gray-500 mt-3">
        Serviços {fmtBrl(forecast.servicesValue)} + ajuda de custo {fmtBrl(forecast.fixedExpenses)}
        {forecast.nfTaxPercent > 0 && (
          <> · NF −{forecast.nfTaxPercent}% ({fmtBrl(forecast.nfTaxAmount)})</>
        )}
      </p>
      <dl className="mt-4 grid grid-cols-2 gap-3 text-sm">
        <div>
          <dt className="text-gray-400 font-semibold">Horas (total)</dt>
          <dd className="font-bold">{forecast.totalHoursText}</dd>
        </div>
        <div>
          <dt className="text-gray-400 font-semibold">Dobradas (P amarelo)</dt>
          <dd className="font-bold text-yellow-700">{forecast.doubledHoursText}</dd>
        </div>
        <div>
          <dt className="text-gray-400 font-semibold">Normais</dt>
          <dd className="font-bold">{forecast.normalHoursText}</dd>
        </div>
      </dl>
      {forecast.halfBugs.length > 0 && (
        <div className="mt-4">
          <p className="text-xs font-bold text-gray-400 uppercase mb-2">2º bug (50%)</p>
          <ul className="text-xs space-y-1 max-h-28 overflow-auto">
            {forecast.halfBugs.map((b) => (
              <li key={b.wiId} className="text-gray-600">
                #{b.wiId} — {b.hours.toFixed(2)}h {b.onYellowDay ? "(amarelo)" : ""} — {b.title}
              </li>
            ))}
          </ul>
        </div>
      )}
      <p className="mt-4 text-xs text-gray-500 leading-relaxed border-t border-gray-100 pt-3">{forecast.nfText}</p>
    </div>
  );
}