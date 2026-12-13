"use client";

import { Sidebar } from "@/components/Sidebar";
import { daycloseApi, getToken, type MonthListItem } from "@/lib/api";
import { useEffect, useState } from "react";
import { usePathname, useRouter } from "next/navigation";

export default function AppLayout({ children }: { children: React.ReactNode }) {
  const router = useRouter();
  const pathname = usePathname();
  const [months, setMonths] = useState<MonthListItem[]>([]);
  const currentYm =
    pathname.match(/\/month\/([\d-]+)/)?.[1] ??
    `${new Date().getFullYear()}-${String(new Date().getMonth() + 1).padStart(2, "0")}`;

  useEffect(() => {
    if (!getToken()) {
      router.replace("/login");
      return;
    }
    daycloseApi.months().then(setMonths).catch(() => router.replace("/login"));
  }, [router]);

  return (
    <div className="flex min-h-screen">
      <Sidebar months={months} currentYm={currentYm} />
      <main className="flex-1 p-8 overflow-auto">{children}</main>
    </div>
  );
}