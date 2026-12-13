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
    let parsed: Record<string, unknown> | null = null;
    try {
      parsed = JSON.parse(body) as Record<string, unknown>;
    } catch {
      /* plain text */
    }
    if (res.status === 428 && parsed?.needsMicrosoftLogin) {
      const err = new Error(String(parsed.message ?? "Login Microsoft necessário")) as Error & {
        needsMicrosoftLogin: true;
        flowId: string;
        userCode: string;
        verificationUri: string;
      };
      err.needsMicrosoftLogin = true;
      err.flowId = String(parsed.flowId);
      err.userCode = String(parsed.userCode);
      err.verificationUri = String(parsed.verificationUri);
      throw err;
    }
  if (parsed) {
      const msg = (parsed.error || parsed.detail || parsed.title) as string | undefined;
      if (msg) throw new Error(msg);
    }
    throw new Error(body || res.statusText);
  }
  return res.json() as Promise<T>;
}

export type MicrosoftDeviceChallenge = {
  needsMicrosoftLogin: true;
  flowId: string;
  userCode: string;
  verificationUri: string;
  message: string;
};

export type MonthListItem = { yearMonth: string; totalHours: string; dayCount: number };

export type WorkbookSidebar = {
  id: number;
  title: string;
  months: MonthListItem[];
};

export type DayCalendar = {
  date: string;
  day: number;
  status: string;
  hours: number;
  completedWork: number;
  doubled: boolean;
  taskCount: number;
};

export type MonthForecast = {
  totalHoursText: string;
  doubledHoursText: string;
  normalHoursText: string;
  servicesValue: number;
  nfTaxPercent: number;
  nfTaxAmount: number;
  fixedExpenses: number;
  invoiceGross: number;
  invoiceTotal: number;
  nfText: string;
  yellowDays: string[];
  halfBugs: { wiId: number; hours: number; title: string; onYellowDay: boolean }[];
};

export type MonthDetail = {
  workbookId: number;
  yearMonth: string;
  days: DayCalendar[];
  forecast: MonthForecast;
  monthTaskCount: number;
};

export type DashboardMonthRow = {
  yearMonth: string;
  invoiceGross: number;
  invoiceTotal: number;
  hoursText: string;
  hoursDecimal: number;
  taskCount: number;
  hourlyRate: number;
};

export type DashboardPayload = {
  workbookId: number;
  workbookTitle: string;
  currentMonth: DashboardMonthRow | null;
  allMonths: DashboardMonthRow[];
};

export type HourlyRateEntry = { effectiveFrom: string; rate: number };

export type SharePointWorkbookCreate = {
  id: number;
  title: string;
  sheetMonths: string[];
};

export const daycloseApi = {
  login: (username: string, password: string) =>
    api<{ token: string }>("/api/auth/login", {
      method: "POST",
      body: JSON.stringify({ username, password }),
    }),
  workbooks: () => api<WorkbookSidebar[]>("/api/workbooks"),
  createWorkbook: (title: string, url: string) =>
    api<SharePointWorkbookCreate>("/api/workbooks", {
      method: "POST",
      body: JSON.stringify({ title, url }),
    }),
  updateWorkbook: (id: number, body: { title?: string; url?: string }) =>
    api<{ id: number; title: string; sheetMonths: string[] }>(`/api/workbooks/${id}`, {
      method: "PUT",
      body: JSON.stringify(body),
    }),
  deleteWorkbook: (id: number) => api<{ ok: boolean }>(`/api/workbooks/${id}`, { method: "DELETE" }),
  refreshWorkbookSheets: (id: number) =>
    api<{ sheetMonths: string[] }>(`/api/workbooks/${id}/refresh-sheets`, { method: "POST" }),
  importWorkbook: (id: number) =>
    api<{ importedDays: number }>(`/api/workbooks/${id}/import`, { method: "POST" }),
  month: (workbookId: number, ym: string) =>
    api<MonthDetail>(`/api/workbooks/${workbookId}/months/${ym}`),
  dashboard: (workbookId: number) =>
    api<DashboardPayload>(`/api/workbooks/${workbookId}/dashboard`),
  workbookHourlyRates: (workbookId: number) =>
    api<{
      workbookId: number;
      hourlyRateNormal: number;
      hourlyRateHistory: HourlyRateEntry[];
      sheetMonths: string[];
    }>(`/api/workbooks/${workbookId}/hourly-rates`),
  updateWorkbookHourlyRates: (
    workbookId: number,
    body: {
      hourlyRateHistory?: HourlyRateEntry[];
      newHourlyRate?: { rate: number; referenceMonth?: string; applyThisMonth: boolean };
    },
  ) =>
    api<{ ok: boolean }>(`/api/workbooks/${workbookId}/hourly-rates`, {
      method: "PUT",
      body: JSON.stringify(body),
    }),
  day: (workbookId: number, date: string) =>
    api<Record<string, unknown>>(`/api/days/${date}?workbookId=${workbookId}`),
  saveDay: (workbookId: number, date: string, body: {
    startTime?: string;
    lunchOutTime?: string;
    lunchInTime?: string;
    endTime?: string;
    breakMinutes: number;
    projectName?: string | null;
  }) =>
    api<{ ok: boolean }>(`/api/days/${date}?workbookId=${workbookId}`, {
      method: "PUT",
      body: JSON.stringify(body),
    }),
  settings: () =>
    api<{
      hourlyRateNormal: number;
      hourlyRateHistory: HourlyRateEntry[];
      fixedExpenses: number;
      nfTaxPercent: number;
      defaultProject: string;
      projectPresets: string[];
    }>("/api/settings"),
  updateSettings: (body: {
    hourlyRateNormal?: number;
    hourlyRateHistory?: HourlyRateEntry[];
    newHourlyRate?: { rate: number; referenceMonth?: string; applyThisMonth: boolean };
    fixedExpenses?: number;
    nfTaxPercent?: number;
    projectPresets?: string[];
  }) => api<{ ok: boolean }>("/api/settings", { method: "PUT", body: JSON.stringify(body) }),
  pushSharePoint: (workbookId: number, date: string, extraIds?: number[]) =>
    api<{ ok: boolean; punchHours?: number; project?: string; ids?: number[] }>(
      `/api/sharepoint/push/${date}?workbookId=${workbookId}`,
      { method: "POST", body: JSON.stringify({ extraIds: extraIds ?? null }) },
    ),
  completeMicrosoftLogin: (flowId: string) =>
    api<{ ok: boolean }>("/api/microsoft/complete", {
      method: "POST",
      body: JSON.stringify({ flowId }),
    }),
  pollAdo: () => api<Record<string, number>>("/api/ado/poll", { method: "POST" }),
};