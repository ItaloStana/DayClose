const KEY = "dayclose_workbook_id";

export function getActiveWorkbookId(): number | null {
  if (typeof window === "undefined") return null;
  const v = localStorage.getItem(KEY);
  if (!v) return null;
  const n = Number(v);
  return Number.isFinite(n) && n > 0 ? n : null;
}

export function setActiveWorkbookId(id: number) {
  if (typeof window === "undefined") return;
  localStorage.setItem(KEY, String(id));
}