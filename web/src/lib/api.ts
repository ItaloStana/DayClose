const API = process.env.NEXT_PUBLIC_DAYCLOSE_API_URL ?? "http://localhost:5080";

export function getToken(): string | null {
  if (typeof window === "undefined") return null;
  return localStorage.getItem("dayclose_token");
}

export function setToken(token: string) {
  localStorage.setItem("dayclose_token", token);
}

export function clearToken() {
  localStorage.removeItem("dayclose_token");
}

async function api<T>(path: string, init?: RequestInit): Promise<T> {
  const headers: Record<string, string> = {
    "Content-Type": "application/json",
    ...(init?.headers as Record<string, string>),
  };
  const token = getToken();
  if (token) headers.Authorization = `Bearer ${token}`;
  const res = await fetch(`${API}${path}`, { ...init, headers });
  if (res.status === 401) {
    clearToken();
    if (typeof window !== "undefined") window.location.href = "/login";
    throw new Error("Não autorizado");
  }
  if (!res.ok) {
    const body = await res.text();
    try {
      const j = JSON.parse(body) as { error?: string; detail?: string; title?: string };
      throw new Error(j.error || j.detail || j.title || body);
    } catch (e) {
      if (e instanceof Error && e.message !== body) throw e;
      throw new Error(body || res.statusText);
    }
  }
  return res.json() as Promise<T>;
}

export type MonthListItem = { yearMonth: string; totalHours: string; dayCount: number };

export type DayCalendar = {
  date: string;
  day: number;
  status: string;
  hours: number;
  completedWork: number;
  doubled: boolean;
};

export type MonthForecast = {
  totalHoursText: string;
  doubledHoursText: string;
  normalHoursText: string;
  servicesValue: number;
  nfTaxPercent: number;
  nfTaxAmount: number;
  fixedExpenses: number;
  invoiceTotal: number;
  nfText: string;
  yellowDays: string[];
  halfBugs: { wiId: number; hours: number; title: string; onYellowDay: boolean }[];
};

export type MonthDetail = {
  yearMonth: string;
  days: DayCalendar[];
  forecast: MonthForecast;
};

export const daycloseApi = {
  login: (username: string, password: string) =>
    api<{ token: string }>("/api/auth/login", {
      method: "POST",
      body: JSON.stringify({ username, password }),
    }),
  months: () => api<MonthListItem[]>("/api/months"),
  month: (ym: string) => api<MonthDetail>(`/api/months/${ym}`),
  day: (date: string) => api<Record<string, unknown>>(`/api/days/${date}`),
  saveDay: (date: string, body: {
    startTime?: string;
    lunchOutTime?: string;
    lunchInTime?: string;
    endTime?: string;
    breakMinutes: number;
  }) =>
    api<{ ok: boolean }>(`/api/days/${date}`, { method: "PUT", body: JSON.stringify(body) }),
  settings: () =>
    api<{ hourlyRateNormal: number; fixedExpenses: number; nfTaxPercent: number; defaultProject: string }>(
      "/api/settings",
    ),
  updateSettings: (body: { hourlyRateNormal?: number; fixedExpenses?: number; nfTaxPercent?: number }) =>
    api<{ ok: boolean }>("/api/settings", { method: "PUT", body: JSON.stringify(body) }),
  importSharePoint: (ym: string) =>
    api<{ importedDays: number }>(`/api/sharepoint/import/${ym}`, { method: "POST" }),
  pollAdo: () => api<Record<string, number>>("/api/ado/poll", { method: "POST" }),
};