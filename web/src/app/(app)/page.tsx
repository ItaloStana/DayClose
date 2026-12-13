"use client";

import { daycloseApi } from "@/lib/api";
import { getActiveWorkbookId, setActiveWorkbookId } from "@/lib/workbookStorage";
import { useRouter } from "next/navigation";
import { useEffect } from "react";

export default function Home() {
  const router = useRouter();

  useEffect(() => {
    const stored = getActiveWorkbookId();
    if (stored) {
      router.replace(`/w/${stored}/dashboard`);
      return;
    }
    daycloseApi
      .workbooks()
      .then((list) => {
        const id = list[0]?.id ?? 1;
        setActiveWorkbookId(id);
        router.replace(`/w/${id}/dashboard`);
      })
      .catch(() => router.replace("/w/1/dashboard"));
  }, [router]);

  return <p className="p-8 text-gray-400">Abrindo dashboard…</p>;
}