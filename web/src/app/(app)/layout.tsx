"use client";

import { Sidebar } from "@/components/Sidebar";
import { daycloseApi, getToken, type WorkbookSidebar } from "@/lib/api";
import { setActiveWorkbookId } from "@/lib/workbookStorage";
import { useEffect, useState } from "react";
import { usePathname, useRouter } from "next/navigation";

export default function AppLayout({ children }: { children: React.ReactNode }) {
  const router = useRouter();
  const pathname = usePathname();
  const [workbooks, setWorkbooks] = useState<WorkbookSidebar[]>([]);

  useEffect(() => {
    if (!getToken()) {
      router.replace("/login");
      return;
    }
    daycloseApi.workbooks().then(setWorkbooks).catch(() => router.replace("/login"));
    const m = pathname.match(/\/w\/(\d+)/);
    if (m) setActiveWorkbookId(Number(m[1]));
  }, [router, pathname]);

  return (
    <div className="flex min-h-screen">
      <Sidebar workbooks={workbooks} />
      <main className="flex-1 p-8 overflow-auto">{children}</main>
    </div>
  );
}